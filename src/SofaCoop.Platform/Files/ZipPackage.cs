using System.IO.Compression;
using SofaCoop.Core;
using SofaCoop.Core.Packages;

namespace SofaCoop.Platform.Files;

public sealed class HashMismatchException(string expected, string actual)
    : Exception($"O arquivo não é o esperado. Esperado {expected}, recebido {actual}.");

/// <summary>
/// Pacote zip já conferido. O arquivo fica aberto e travado para escrita desde o cálculo do hash,
/// então o que se extrai é exatamente o que foi conferido.
/// </summary>
public sealed class ZipPackage : IPackageContents, IDisposable
{
    private readonly ZipArchive _archive;
    private readonly Dictionary<SafeRelativePath, ZipArchiveEntry> _entries;

    private ZipPackage(ZipArchive archive, IReadOnlyList<PackageEntry> files, Dictionary<SafeRelativePath, ZipArchiveEntry> entries)
    {
        _archive = archive;
        Entries = files;
        _entries = entries;
    }

    public IReadOnlyList<PackageEntry> Entries { get; }

    /// <summary>Zip ou 7z, pelo começo do arquivo. O hash é conferido antes de interpretar qualquer coisa.</summary>
    public static IPackageContents OpenAny(string path, string expectedSha256, ArchiveLimits limits)
    {
        var stream = Verify(path, expectedSha256);
        Span<byte> start = stackalloc byte[6];
        var read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        stream.Position = 0;
        if (read == start.Length && start.SequenceEqual<byte>([0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C]))
        {
            try
            {
                return new SevenZipPackage(stream, limits);
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }

        stream.Dispose();
        return Open(path, expectedSha256, limits);
    }

    private static FileStream Verify(string path, string expectedSha256)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            var actual = FileHash.Compute(stream);
            if (!actual.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase)) throw new HashMismatchException(expectedSha256, actual);
            stream.Position = 0;
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public static ZipPackage Open(string path, string expectedSha256, ArchiveLimits limits)
    {
        var stream = Verify(path, expectedSha256);
        ZipArchive? archive = null;
        try
        {
            archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var raw = archive.Entries.Select(e => new RawArchiveEntry(e.FullName, e.Length, e.CompressedLength, e.ExternalAttributes)).ToList();
            var files = ArchivePolicy.Check(raw, limits);
            var entries = archive.Entries.Where(e => e.FullName[^1] is not ('/' or '\\')).ToDictionary(e => SafeRelativePath.Parse(e.FullName));
            return new ZipPackage(archive, files, entries);
        }
        catch
        {
            archive?.Dispose();
            stream.Dispose();
            throw;
        }
    }

    /// <summary>O tamanho declarado no zip pode mentir; a leitura para assim que passar dele.</summary>
    public Stream Open(SafeRelativePath path) => new ExactLengthStream(_entries[path].Open(), _entries[path].Length);

    public void Dispose() => _archive.Dispose();
}
