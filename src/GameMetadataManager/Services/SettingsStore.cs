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
            var settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream) ?? new AppSettings();
            settings.ApiCredentials ??= new Dictionary<string, string>();
            return settings;
        }
        catch (JsonException) { return new AppSettings(); }
        catch (IOException) { return new AppSettings(); }
    }

    public async Task SaveAsync(AppSettings settings)
    {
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
