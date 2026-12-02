using System.Text.Json;
using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

public sealed class MetadataJsonStore
{
    public async Task SaveAsync(string path, IEnumerable<GameMetadata> games, CancellationToken token = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, games,
            new JsonSerializerOptions { WriteIndented = true }, token);
    }

    public async Task<List<GameMetadata>> LoadAsync(string path, CancellationToken token = default)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<GameMetadata>>(stream, cancellationToken: token) ?? [];
    }
}
