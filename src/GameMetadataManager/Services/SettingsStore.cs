using System.Text.Json;

namespace GameMetadataManager.Services;

public sealed class AppSettings
{
    public string LastRomFolder { get; set; } = "";
    public string LastPlatformId { get; set; } = "";
    public string OutputFolder { get; set; } = "";
    public Dictionary<string, string> ApiCredentials { get; set; } = new();
    public string ProxyAddress { get; set; } = "";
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
            await using var stream = File.OpenRead(_path);
            return await JsonSerializer.DeserializeAsync<AppSettings>(stream) ?? new AppSettings();
        }
        catch (JsonException) { return new AppSettings(); }
        catch (IOException) { return new AppSettings(); }
    }

    public async Task SaveAsync(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        await using var stream = File.Create(_path);
        await JsonSerializer.SerializeAsync(stream, settings,
            new JsonSerializerOptions { WriteIndented = true });
    }
}
