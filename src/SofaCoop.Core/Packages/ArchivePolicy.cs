namespace SofaCoop.Core.Packages;

public sealed record ArchiveLimits(int MaxEntries, long MaxTotalBytes, long MaxRatio)
{
    public static ArchiveLimits Default { get; } = new(20_000, 4L * 1024 * 1024 * 1024, 200);
}

/// <param name="Name">Nome como está no arquivo.</param>
/// <param name="Length">Tamanho declarado depois de extrair.</param>
/// <param name="CompressedLength">Tamanho dentro do arquivo.</param>
/// <param name="ExternalAttributes">Atributos do sistema de origem; os 16 bits altos são o modo Unix.</param>
public sealed record RawArchiveEntry(string Name, long Length, long CompressedLength, int ExternalAttributes);

public sealed class UnsafeArchiveException(string reason) : Exception($"Pacote recusado: {reason}");

/// <summary>Decide se um arquivo compactado pode ser extraído, antes de extrair qualquer byte.</summary>
public static class ArchivePolicy
{
    // Abaixo disso a taxa de compressão não representa risco: um texto repetitivo pequeno passa de 200:1.
    private const long RatioFloorBytes = 1024 * 1024;
    private const int UnixTypeMask = 0xF000;
    private const int UnixRegularFile = 0x8000;
    private const int UnixDirectory = 0x4000;

    /// <returns>Só os arquivos; pastas são criadas conforme a necessidade.</returns>
    public static IReadOnlyList<PackageEntry> Check(IReadOnlyList<RawArchiveEntry> entries, ArchiveLimits limits)
    {
        if (entries.Count > limits.MaxEntries) throw new UnsafeArchiveException($"mais de {limits.MaxEntries} itens");

        var files = new List<PackageEntry>();
        var seen = new HashSet<SafeRelativePath>();
        long total = 0;
        foreach (var entry in entries)
        {
            var unixType = (entry.ExternalAttributes >> 16) & UnixTypeMask;
            if (unixType is not (0 or UnixRegularFile or UnixDirectory)) throw new UnsafeArchiveException($"link ou item especial: {entry.Name}");

            var path = SafeRelativePath.Parse(entry.Name);
            if (entry.Name[^1] is '/' or '\\')
            {
                if (entry.Length != 0) throw new UnsafeArchiveException($"pasta com conteúdo: {entry.Name}");
                continue;
            }

            if (!seen.Add(path)) throw new UnsafeArchiveException($"item repetido: {entry.Name}");
            if (entry.Length < 0 || entry.Length > limits.MaxTotalBytes - total) throw new UnsafeArchiveException("tamanho total acima do limite");
            total += entry.Length;
            if (entry.Length > RatioFloorBytes && entry.Length / Math.Max(1, entry.CompressedLength) > limits.MaxRatio)
                throw new UnsafeArchiveException($"compressão suspeita: {entry.Name}");
            files.Add(new PackageEntry(path, entry.Length));
        }

        return files;
    }
}
