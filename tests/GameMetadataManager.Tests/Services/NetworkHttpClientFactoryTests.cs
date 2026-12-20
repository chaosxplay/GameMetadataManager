using System.Net;
using System.Net.Sockets;
using System.Text;
using GameMetadataManager.Services;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class NetworkHttpClientFactoryTests
{
    [Fact]
    public void Create_RejectsNullSettings()
    {
        Assert.Throws<ArgumentNullException>(() =>
            NetworkHttpClientFactory.Create(null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NONE")]
    [InlineData("DIRECT")]
    public void Create_UsesDirectConnectionWhenProxyIsDisabled(string? proxyType)
    {
        using var client = NetworkHttpClientFactory.Create(new AppSettings
        {
            ProxyType = proxyType ?? ""
        });

        Assert.Equal(TimeSpan.FromMinutes(5), client.Timeout);
    }

    [Fact]
    public void Create_UsesRequestedTimeout()
    {
        var timeout = TimeSpan.FromSeconds(37);
        using var client = NetworkHttpClientFactory.Create(new AppSettings(), timeout);

        Assert.Equal(timeout, client.Timeout);
    }

    [Theory]
    [InlineData("HTTP")]
    [InlineData("HTTPS")]
    [InlineData("SOCKS5")]
    [InlineData("SOCKS")]
    public void Create_RejectsProxyWithoutAddress(string proxyType)
    {
        var settings = new AppSettings
        {
            ProxyType = proxyType,
            ProxyAddress = "",
            ProxyPort = 1080
        };

        Assert.Throws<ArgumentException>(() => NetworkHttpClientFactory.Create(settings));
    }

    [Theory]
    [InlineData("HTTP")]
    [InlineData("HTTPS")]
    [InlineData("SOCKS5")]
    [InlineData("SOCKS")]
    public void Create_RejectsProxyWithInvalidPort(string proxyType)
    {
        var settings = new AppSettings
        {
            ProxyType = proxyType,
            ProxyAddress = "127.0.0.1",
            ProxyPort = 65536
        };

        Assert.Throws<ArgumentException>(() => NetworkHttpClientFactory.Create(settings));
    }

    [Fact]
    public void Create_RejectsUnknownProxyType()
    {
        var settings = new AppSettings { ProxyType = "SHADOWSOCKS" };

        Assert.Throws<ArgumentException>(() => NetworkHttpClientFactory.Create(settings));
    }

    [Theory]
    [InlineData("HTTP")]
    [InlineData("HTTPS")]
    [InlineData("SOCKS5")]
    [InlineData("SOCKS")]
    public void Create_AcceptsConfiguredProxy(string proxyType)
    {
        var settings = new AppSettings
        {
            ProxyType = proxyType,
            ProxyAddress = "127.0.0.1",
            ProxyPort = 8080
        };

        using var client = NetworkHttpClientFactory.Create(settings);

        Assert.Equal(TimeSpan.FromMinutes(5), client.Timeout);
    }

    [Fact]
    public async Task Create_Socks5ProxyCompletesNoAuthenticationHandshake()
    {
        await AssertSocks5RoundTripAsync(useCredentials: false);
    }

    [Fact]
    public async Task Create_Socks5ProxyCompletesUsernamePasswordHandshake()
    {
        await AssertSocks5RoundTripAsync(useCredentials: true);
    }

    private static async Task AssertSocks5RoundTripAsync(bool useCredentials)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var proxyPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var serverTask = HandleSocks5ConnectionAsync(listener, useCredentials, timeout.Token);
        using var client = NetworkHttpClientFactory.Create(new AppSettings
        {
            ProxyType = "SOCKS5",
            ProxyAddress = "127.0.0.1",
            ProxyPort = proxyPort,
            ProxyUsername = useCredentials ? "gmm-user" : "",
            ProxyPassword = useCredentials ? "p@ssword" : ""
        });

        using var response = await client.GetAsync("http://example.test/metadata", timeout.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("OK", await response.Content.ReadAsStringAsync(timeout.Token));
        await serverTask;
    }

    private static async Task HandleSocks5ConnectionAsync(
        TcpListener listener, bool useCredentials, CancellationToken cancellationToken)
    {
        using var connection = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = connection.GetStream();

        var greeting = await ReadExactlyAsync(stream, useCredentials ? 4 : 3, cancellationToken);
        Assert.Equal(
            useCredentials
                ? new byte[] { 0x05, 0x02, 0x00, 0x02 }
                : new byte[] { 0x05, 0x01, 0x00 },
            greeting);

        await stream.WriteAsync(
            useCredentials ? new byte[] { 0x05, 0x02 } : new byte[] { 0x05, 0x00 },
            cancellationToken);

        if (useCredentials)
        {
            var authHeader = await ReadExactlyAsync(stream, 2, cancellationToken);
            Assert.Equal(new byte[] { 0x01, 0x08 }, authHeader);
            var username = await ReadExactlyAsync(stream, 8, cancellationToken);
            Assert.Equal(Encoding.UTF8.GetBytes("gmm-user"), username);
            var passwordLength = await ReadExactlyAsync(stream, 1, cancellationToken);
            Assert.Equal((byte)8, passwordLength[0]);
            var password = await ReadExactlyAsync(stream, passwordLength[0], cancellationToken);
            Assert.Equal(Encoding.UTF8.GetBytes("p@ssword"), password);
            await stream.WriteAsync(new byte[] { 0x01, 0x00 }, cancellationToken);
        }

        var connectHeader = await ReadExactlyAsync(stream, 4, cancellationToken);
        Assert.Equal(new byte[] { 0x05, 0x01, 0x00, 0x03 }, connectHeader);
        var domainLength = await ReadExactlyAsync(stream, 1, cancellationToken);
        var domain = await ReadExactlyAsync(stream, domainLength[0], cancellationToken);
        Assert.Equal("example.test", Encoding.ASCII.GetString(domain));
        var port = await ReadExactlyAsync(stream, 2, cancellationToken);
        Assert.Equal(new byte[] { 0x00, 0x50 }, port);

        await stream.WriteAsync(
            new byte[] { 0x05, 0x00, 0x00, 0x01, 127, 0, 0, 1, 0x12, 0x34 },
            cancellationToken);

        await ReadHttpRequestHeadersAsync(stream, cancellationToken);
        var httpResponse = Encoding.ASCII.GetBytes(
            "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK");
        await stream.WriteAsync(httpResponse, cancellationToken);
    }

    private static async Task<byte[]> ReadExactlyAsync(
        Stream stream, int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);
            if (read == 0) throw new EndOfStreamException();
            offset += read;
        }

        return buffer;
    }

    private static async Task ReadHttpRequestHeadersAsync(
        Stream stream, CancellationToken cancellationToken)
    {
        var matched = 0;
        var terminator = new byte[] { 13, 10, 13, 10 };
        var buffer = new byte[1];
        while (matched < terminator.Length)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0) throw new EndOfStreamException();
            matched = buffer[0] == terminator[matched]
                ? matched + 1
                : buffer[0] == terminator[0] ? 1 : 0;
        }
    }
}
