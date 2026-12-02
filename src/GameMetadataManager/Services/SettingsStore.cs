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
    public string ProxyAddress { get; set; } = "";
    public Dictionary<string, string> ScreenScraperSystemIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class SettingsStore
{
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GameMetadataManager", "settings.json");

    public async Task<AppSettings> LoadAsync()
    {
        if (!File.Exists(_path)) return new AppSettings();
        try
        {
            var json = await File.ReadAllTextAsync(_path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            settings.ApiCredentials ??= new Dictionary<string, string>();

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
