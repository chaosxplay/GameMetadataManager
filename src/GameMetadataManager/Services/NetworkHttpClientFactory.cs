using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace GameMetadataManager.Services;

/// <summary>
/// Application-wide outbound HTTP client factory. All network features use the
/// same configured proxy, matching the SOCKS5 ConnectCallback implementation
/// used by Skyscraper GUI.
/// </summary>
public static class NetworkHttpClientFactory
{
    public static HttpClient Create(AppSettings settings, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(20),
            UseProxy = false,
            // Some metadata APIs (including ArcadeDB) return compressed payloads.
            // Decompress transparently before callers read JSON or media content.
            AutomaticDecompression = DecompressionMethods.GZip |
                                     DecompressionMethods.Deflate |
                                     DecompressionMethods.Brotli
        };
        var proxyType = string.IsNullOrWhiteSpace(settings.ProxyType)
            ? "NONE" : settings.ProxyType.Trim().ToUpperInvariant();

        if (proxyType is "SOCKS5" or "SOCKS")
        {
            var host = settings.ProxyAddress?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(host))
                throw new ArgumentException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_001"), nameof(settings));
            if (settings.ProxyPort is < 1 or > 65535)
                throw new ArgumentException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_002"), nameof(settings));
            handler.ConnectCallback = (context, token) => ConnectThroughSocks5(
                context.DnsEndPoint, host, settings.ProxyPort,
                settings.ProxyUsername ?? "", settings.ProxyPassword ?? "", token);
        }
        else if (proxyType is "HTTP" or "HTTPS")
        {
            var host = settings.ProxyAddress?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(host))
                throw new ArgumentException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_003"), nameof(settings));
            if (settings.ProxyPort is < 1 or > 65535)
                throw new ArgumentException(GameMetadataManager.UiText.Get("Legacy_0042"), nameof(settings));
            var scheme = proxyType == "HTTPS" ? "https" : "http";
            var proxy = new WebProxy(new UriBuilder(scheme, host.Trim('[', ']'), settings.ProxyPort).Uri);
            if (!string.IsNullOrWhiteSpace(settings.ProxyUsername))
                proxy.Credentials = new NetworkCredential(settings.ProxyUsername, settings.ProxyPassword ?? "");
            handler.Proxy = proxy;
            handler.UseProxy = true;
        }
        else if (proxyType is not ("NONE" or "DIRECT" or ""))
        {
            throw new ArgumentException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_004"), nameof(settings));
        }

        return new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromMinutes(5) };
    }

    // Ported from Skyscraper GUI's ConnectThroughSocks5 implementation.
    private static async ValueTask<Stream> ConnectThroughSocks5(
        DnsEndPoint destination, string proxyHost, int proxyPort,
        string username, string password, CancellationToken token)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(proxyHost, proxyPort, token);
            var stream = new NetworkStream(socket, ownsSocket: true);
            var useAuth = !string.IsNullOrEmpty(username);
            await stream.WriteAsync(useAuth
                ? new byte[] { 0x05, 0x02, 0x00, 0x02 }
                : new byte[] { 0x05, 0x01, 0x00 }, token);

            var method = await ReadSocksBytes(stream, 2, token);
            if (method[0] != 0x05 || method[1] == 0xFF)
                throw new IOException(GameMetadataManager.UiText.Get("Legacy_0839"));

            if (method[1] == 0x02)
            {
                if (!useAuth) throw new IOException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_005"));
                var userBytes = Encoding.UTF8.GetBytes(username);
                var passBytes = Encoding.UTF8.GetBytes(password);
                if (userBytes.Length is 0 or > 255 || passBytes.Length > 255)
                    throw new IOException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_006"));
                var auth = new byte[3 + userBytes.Length + passBytes.Length];
                auth[0] = 0x01;
                auth[1] = (byte)userBytes.Length;
                Buffer.BlockCopy(userBytes, 0, auth, 2, userBytes.Length);
                auth[2 + userBytes.Length] = (byte)passBytes.Length;
                Buffer.BlockCopy(passBytes, 0, auth, 3 + userBytes.Length, passBytes.Length);
                await stream.WriteAsync(auth, token);
                var authReply = await ReadSocksBytes(stream, 2, token);
                if (authReply[1] != 0x00) throw new IOException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_007"));
            }
            else if (method[1] != 0x00)
                throw new IOException(GameMetadataManager.UiText.Format("NetworkHttpClientFactory_Message_008", method[1]));

            byte[] addressBytes;
            byte addressType;
            if (IPAddress.TryParse(destination.Host, out var ip))
            {
                addressBytes = ip.GetAddressBytes();
                addressType = ip.AddressFamily == AddressFamily.InterNetwork ? (byte)0x01 : (byte)0x04;
            }
            else
            {
                var domain = Encoding.ASCII.GetBytes(new IdnMapping().GetAscii(destination.Host));
                if (domain.Length is 0 or > 255) throw new IOException(GameMetadataManager.UiText.Get("Legacy_0841"));
                addressBytes = new byte[1 + domain.Length];
                addressBytes[0] = (byte)domain.Length;
                Buffer.BlockCopy(domain, 0, addressBytes, 1, domain.Length);
                addressType = 0x03;
            }

            using var request = new MemoryStream();
            request.Write(new byte[] { 0x05, 0x01, 0x00, addressType });
            request.Write(addressBytes);
            request.WriteByte((byte)(destination.Port >> 8));
            request.WriteByte((byte)(destination.Port & 0xFF));
            await stream.WriteAsync(request.ToArray(), token);

            var reply = await ReadSocksBytes(stream, 4, token);
            if (reply[0] != 0x05 || reply[1] != 0x00)
                throw new IOException(GameMetadataManager.UiText.Format("NetworkHttpClientFactory_Message_009", reply[1]));
            var boundAddressLength = reply[3] switch
            {
                0x01 => 4,
                0x04 => 16,
                0x03 => (await ReadSocksBytes(stream, 1, token))[0],
                _ => throw new IOException(GameMetadataManager.UiText.Get("NetworkHttpClientFactory_Message_010"))
            };
            _ = await ReadSocksBytes(stream, boundAddressLength + 2, token);
            return stream;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static async Task<byte[]> ReadSocksBytes(Stream stream, int count, CancellationToken token)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, count - offset), token);
            if (read == 0) throw new EndOfStreamException(GameMetadataManager.UiText.Get("Legacy_0843"));
            offset += read;
        }
        return buffer;
    }
}
