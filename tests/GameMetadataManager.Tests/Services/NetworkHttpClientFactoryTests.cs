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
}
