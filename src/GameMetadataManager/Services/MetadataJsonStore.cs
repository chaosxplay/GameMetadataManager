using System.Text.Json;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class MetadataJsonStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public async Task SaveAsync(string path, IEnumerable<GameMetadata> games, CancellationToken token = default)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                64 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, games, JsonOptions, token);
                await stream.FlushAsync(token);
            }
            token.ThrowIfCancellationRequested();
            File.Move(tempPath, fullPath, true);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    public async Task<List<GameMetadata>> LoadAsync(string path, CancellationToken token = default)
    {
        await using var stream = File.OpenRead(path);
        var games = await JsonSerializer.DeserializeAsync<List<GameMetadata>>(stream, cancellationToken: token) ?? [];
        foreach (var game in games)
        {
            if (string.IsNullOrWhiteSpace(game.Id)) game.Id = Guid.NewGuid().ToString("N");
            game.Media ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            game.SourceGameIds ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        return games;
    }
}
