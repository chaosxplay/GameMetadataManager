using System.Buffers;
using System.Security.Cryptography;

namespace GameMetadataManager.Services;

/// <summary>
/// Computes all hashes in one sequential pass so large ROM images are not read three times.
/// </summary>
public static class HashService
{
    private static readonly uint[] Crc32Table = CreateCrc32Table();

    public static async Task<RomHashes> ComputeAllAsync(string path, CancellationToken token = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            1024 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        var buffer = ArrayPool<byte>.Shared.Rent(1024 * 1024);
        var crc = 0xFFFFFFFFu;
        long size = 0;
        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), token)) > 0)
            {
                md5.AppendData(buffer, 0, read);
                sha1.AppendData(buffer, 0, read);
                for (var i = 0; i < read; i++)
                    crc = Crc32Table[(crc ^ buffer[i]) & 0xFF] ^ (crc >> 8);
                size += read;
            }

            return new RomHashes(
                size,
                (crc ^ 0xFFFFFFFFu).ToString("x8"),
                Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant(),
                Convert.ToHexString(sha1.GetHashAndReset()).ToLowerInvariant());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public static async Task<string> ComputeMd5Async(string path, CancellationToken token = default) =>
        (await ComputeAllAsync(path, token)).Md5;

    public static async Task<string> ComputeSha1Async(string path, CancellationToken token = default) =>
        (await ComputeAllAsync(path, token)).Sha1;

    private static uint[] CreateCrc32Table()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            table[i] = value;
        }
        return table;
    }
}

public sealed record RomHashes(long SizeBytes, string Crc32, string Md5, string Sha1);
