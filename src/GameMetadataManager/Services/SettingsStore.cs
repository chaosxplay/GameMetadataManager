using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameMetadataManager.Services;

public sealed class AppSettings
{
    public string LastRomFolder { get; set; } = "";
    public string LastPlatformId { get; set; } = "";
    public string OutputFolder { get; set; } = "";
    [JsonIgnore]
    public Dictionary<string, string> ApiCredentials { get; set; } = new();
    public string EncryptedApiCredentials { get; set; } = "";
    public string ProxyType { get; set; } = "NONE";
    public string ProxyAddress { get; set; } = "";
    public int ProxyPort { get; set; }
    public string ProxyUsername { get; set; } = "";
    [JsonIgnore]
    public string ProxyPassword { get; set; } = "";
    public string EncryptedProxyPassword { get; set; } = "";
    public Dictionary<string, string> ScreenScraperSystemIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class SettingsStore
{
    private readonly string _path = AppPaths.SettingsFilePath;

    private static string LegacySettingsFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GameMetadataManager", "settings.json");

    public async Task<AppSettings> LoadAsync()
    {
        // Import settings from versions that stored them under LocalAppData.
        // Keep the original file untouched as a recovery copy.
        if (!File.Exists(_path))
            await TryMigrateLegacySettingsAsync();

        if (!File.Exists(_path)) return new AppSettings();
        try
        {
            var json = await File.ReadAllTextAsync(_path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            settings.ApiCredentials ??= new Dictionary<string, string>();
            settings.ProxyType = string.IsNullOrWhiteSpace(settings.ProxyType) ? "NONE" : settings.ProxyType;
            // Migrate the previous combined host:port setting to separate fields.
            if (settings.ProxyPort <= 0 && !string.IsNullOrWhiteSpace(settings.ProxyAddress))
            {
                var legacyAddress = settings.ProxyAddress.Trim();
                if (Uri.TryCreate(legacyAddress, UriKind.Absolute, out var legacyUri) &&
                    !string.IsNullOrWhiteSpace(legacyUri.Host) && legacyUri.Port > 0)
                {
                    settings.ProxyAddress = legacyUri.Host;
                    settings.ProxyPort = legacyUri.Port;
                }
                else if (Uri.TryCreate("http://" + legacyAddress, UriKind.Absolute, out legacyUri) &&
                         !string.IsNullOrWhiteSpace(legacyUri.Host) && legacyUri.Port > 0 &&
                         legacyAddress.Contains(':'))
                {
                    settings.ProxyAddress = legacyUri.Host;
                    settings.ProxyPort = legacyUri.Port;
                }
            }
            if (!string.IsNullOrWhiteSpace(settings.EncryptedProxyPassword))
            {
                try
                {
                    var protectedProxyPassword = Convert.FromBase64String(settings.EncryptedProxyPassword);
                    var proxyPasswordBytes = CredentialProtection.Unprotect(protectedProxyPassword);
                    try { settings.ProxyPassword = Encoding.UTF8.GetString(proxyPasswordBytes); }
                    finally { CryptographicOperations.ZeroMemory(proxyPasswordBytes); }
                }
                catch (Exception ex) when (ex is CryptographicException or FormatException)
                {
                    settings.ProxyPassword = "";
                }
            }

            if (!string.IsNullOrWhiteSpace(settings.EncryptedApiCredentials))
            {
                try
                {
                    var protectedBytes = Convert.FromBase64String(settings.EncryptedApiCredentials);
                    var plaintext = CredentialProtection.Unprotect(protectedBytes);
                    try
                    {
                        settings.ApiCredentials = JsonSerializer.Deserialize<Dictionary<string, string>>(plaintext)
                            ?? new Dictionary<string, string>();
                    }
                    finally { CryptographicOperations.ZeroMemory(plaintext); }
                }
                catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException)
                {
                    settings.ApiCredentials = new Dictionary<string, string>();
                }
            }
            else
            {
                // Migrate credentials written by older versions in plain JSON.
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.TryGetProperty("ApiCredentials", out var legacy) &&
                    legacy.ValueKind == JsonValueKind.Object)
                {
                    settings.ApiCredentials = JsonSerializer.Deserialize<Dictionary<string, string>>(legacy.GetRawText())
                        ?? new Dictionary<string, string>();
                    if (settings.ApiCredentials.Count > 0)
                        await SaveAsync(settings);
                }
            }
            return settings;
        }
        catch (JsonException) { return new AppSettings(); }
        catch (IOException) { return new AppSettings(); }
    }

    private async Task TryMigrateLegacySettingsAsync()
    {
        var legacyPath = LegacySettingsFilePath;
        if (string.Equals(Path.GetFullPath(legacyPath), Path.GetFullPath(_path),
                StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(legacyPath))
            return;

        try
        {
            var legacyJson = await File.ReadAllTextAsync(legacyPath);
            var migratedSettings = JsonSerializer.Deserialize<AppSettings>(legacyJson);
            if (migratedSettings is null)
                return;

            migratedSettings.ApiCredentials ??= new Dictionary<string, string>();
            migratedSettings.ScreenScraperSystemIds ??=
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // ApiCredentials was serialized as plaintext in older versions,
            // but is JsonIgnore in the current model. Read it explicitly.
            using (var document = JsonDocument.Parse(legacyJson))
            {
                if (document.RootElement.TryGetProperty("ApiCredentials", out var credentials) &&
                    credentials.ValueKind == JsonValueKind.Object)
                {
                    migratedSettings.ApiCredentials =
                        JsonSerializer.Deserialize<Dictionary<string, string>>(credentials.GetRawText())
                        ?? new Dictionary<string, string>();
                }
            }

            // SaveAsync encrypts imported API credentials with DPAPI before
            // writing the new package-local file.
            await SaveAsync(migratedSettings);
        }
        catch (Exception ex) when (ex is JsonException or IOException or
                                   UnauthorizedAccessException or CryptographicException or
                                   FormatException)
        {
            // Do not block startup or alter the legacy file if migration fails.
        }
    }

    public async Task SaveAsync(AppSettings settings)
    {
        settings.ApiCredentials ??= new Dictionary<string, string>();
        if (settings.ApiCredentials.Count == 0)
            settings.EncryptedApiCredentials = "";
        else
        {
            var plaintext = JsonSerializer.SerializeToUtf8Bytes(settings.ApiCredentials);
            try
            {
                settings.EncryptedApiCredentials = Convert.ToBase64String(CredentialProtection.Protect(plaintext));
            }
            finally { CryptographicOperations.ZeroMemory(plaintext); }
        }

        if (string.IsNullOrEmpty(settings.ProxyPassword))
            settings.EncryptedProxyPassword = "";
        else
        {
            var proxyPasswordBytes = Encoding.UTF8.GetBytes(settings.ProxyPassword);
            try
            {
                settings.EncryptedProxyPassword = Convert.ToBase64String(CredentialProtection.Protect(proxyPasswordBytes));
            }
            finally { CryptographicOperations.ZeroMemory(proxyPasswordBytes); }
        }

        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".settings.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, settings,
                    new JsonSerializerOptions { WriteIndented = true });
                await stream.FlushAsync();
            }
            File.Move(tempPath, _path, true);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
}
