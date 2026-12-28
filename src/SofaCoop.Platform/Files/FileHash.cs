using System.Security.Cryptography;

namespace SofaCoop.Platform.Files;

public static class FileHash
{
    public static string Compute(Stream stream) => Convert.ToHexStringLower(SHA256.HashData(stream));

    public static string Compute(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Compute(stream);
    }

    public static string? ComputeIfExists(string path) => File.Exists(path) ? Compute(path) : null;
}
