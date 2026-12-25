using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

namespace GameMetadataManager.Services;

public sealed class AppSettings
{
    public string UiLanguage { get; set; } = "zh-CN";
    public string TranslationTargetLanguage { get; set; } = "zh-CN";
    public string LastRomFolder { get; set; } = "";
    public string LastPlatformId { get; set; } = "";
    public string OutputFolder { get; set; } = "";
    public Dictionary<string, List<string>> SourceMediaCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, List<string>> SourceDataCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, List<string>> SourceRegionPriorities { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> EnabledMetadataSources { get; set; } = ["ScreenScraper"];
    public string LastSelectedMetadataSource { get; set; } = "ScreenScraper";
    public MiximageOptions Miximage { get; set; } = new();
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
}

public sealed class SettingsStore
{
    private static readonly SemaphoreSlim SaveGate = new(1, 1);
    private readonly string _path;

    public SettingsStore(string? path = null)
    {
        _path = string.IsNullOrWhiteSpace(path) ? AppPaths.SettingsFilePath : Path.GetFullPath(path);
    }

    public async Task<AppSettings> LoadAsync()
    {
        if (!File.Exists(_path)) return new AppSettings();
        try
        {
            var json = await File.ReadAllTextAsync(_path);
            var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            settings.UiLanguage = settings.UiLanguage is "zh-TW" or "en" ? settings.UiLanguage : "zh-CN";
            settings.TranslationTargetLanguage = settings.TranslationTargetLanguage is
                "zh-TW" or "en" or "ja" or "ko" or "es" or "fr" or "de" or "pt" or "ru" or
                "ar" or "hi" or "th" or "vi" or "id" or "tr" or "it" or "nl" or "pl" or
                "uk" or "sv" or "el" or "he"
                ? settings.TranslationTargetLanguage : "zh-CN";
            settings.ApiCredentials ??= new Dictionary<string, string>();
            settings.SourceMediaCategories ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            settings.SourceDataCategories ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            settings.SourceRegionPriorities ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            settings.EnabledMetadataSources ??= ["ScreenScraper"];
            settings.Miximage ??= new MiximageOptions();
            settings.LastSelectedMetadataSource = string.IsNullOrWhiteSpace(settings.LastSelectedMetadataSource)
                ? "ScreenScraper" : settings.LastSelectedMetadataSource;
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

    public async Task SaveLastRomFolderAsync(string folder, string? platformId = null)
    {
        if (string.IsNullOrWhiteSpace(folder))
            throw new ArgumentException("ROM folder path cannot be empty.", nameof(folder));

        var normalizedFolder = Path.GetFullPath(folder);
        await SaveGate.WaitAsync();
        try
        {
            JsonObject document;
            if (File.Exists(_path))
            {
                var existingJson = await File.ReadAllTextAsync(_path);
                document = JsonNode.Parse(existingJson) as JsonObject
                    ?? throw new InvalidDataException("The settings file root must be a JSON object.");
            }
            else
            {
                document = JsonSerializer.SerializeToNode(new AppSettings())!.AsObject();
            }

            document["LastRomFolder"] = normalizedFolder;
            if (platformId is not null)
                document["LastPlatformId"] = platformId;

            await WriteJsonAtomicallyAsync(document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            SaveGate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings)
    {
        await SaveGate.WaitAsync();
        try
        {
            // Preserve the latest folder/platform values: UI settings dialogs may save
            // an older in-memory snapshot after a folder scan has completed.
            if (File.Exists(_path))
            {
                using var existingDocument = JsonDocument.Parse(await File.ReadAllTextAsync(_path));
                if (existingDocument.RootElement.TryGetProperty("LastRomFolder", out var savedFolder) &&
                    savedFolder.ValueKind == JsonValueKind.String)
                    settings.LastRomFolder = savedFolder.GetString() ?? "";
                if (existingDocument.RootElement.TryGetProperty("LastPlatformId", out var savedPlatform) &&
                    savedPlatform.ValueKind == JsonValueKind.String)
                    settings.LastPlatformId = savedPlatform.GetString() ?? "";
            }

            settings.ApiCredentials ??= new Dictionary<string, string>();
            settings.SourceMediaCategories ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            settings.SourceDataCategories ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            settings.SourceRegionPriorities ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            settings.EnabledMetadataSources ??= ["ScreenScraper"];
            settings.Miximage ??= new MiximageOptions();
            settings.LastSelectedMetadataSource = string.IsNullOrWhiteSpace(settings.LastSelectedMetadataSource)
                ? "ScreenScraper" : settings.LastSelectedMetadataSource;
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

            await WriteJsonAtomicallyAsync(JsonSerializer.Serialize(settings,
                new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            SaveGate.Release();
        }
    }

    private async Task WriteJsonAtomicallyAsync(string json)
    {
        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".settings.{Guid.NewGuid():N}.tmp");
        try
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(bytes);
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
