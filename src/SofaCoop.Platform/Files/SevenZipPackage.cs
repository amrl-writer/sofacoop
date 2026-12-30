using SharpCompress.Archives.SevenZip;
using SofaCoop.Core;
using SofaCoop.Core.Packages;

namespace SofaCoop.Platform.Files;

/// <summary>Pacote 7z, com as mesmas regras do zip: hash antes de abrir, arquivo travado e só caminho seguro.</summary>
internal sealed class SevenZipPackage : IPackageContents, IDisposable
{
    private readonly Stream _stream;
    private readonly SevenZipArchive _archive;
    private readonly Dictionary<SafeRelativePath, SevenZipArchiveEntry> _entries;

    /// <param name="stream">Já conferido. Passa a ser deste objeto, se der certo.</param>
    /// <param name="limits">O que se aceita extrair.</param>
    public SevenZipPackage(Stream stream, ArchiveLimits limits)
    {
        _stream = stream;
        var size = stream.Length;
        _archive = (SevenZipArchive)SevenZipArchive.OpenArchive(stream);
        try
        {
            // No 7z os arquivos são comprimidos juntos: o tamanho comprimido que vale é o do pacote inteiro.
            var raw = _archive.Entries.Select(e => new RawArchiveEntry(e.IsDirectory ? e.Key!.TrimEnd('/') + "/" : e.Key!, e.Size, size, e.Attrib ?? 0)).ToList();
            Entries = ArchivePolicy.Check(raw, limits);
            _entries = _archive.Entries.Where(e => !e.IsDirectory).ToDictionary(e => SafeRelativePath.Parse(e.Key!));
        }
        catch
        {
            _archive.Dispose();
            throw;
        }
    }

    public IReadOnlyList<PackageEntry> Entries { get; }

    public Stream Open(SafeRelativePath path) => new ExactLengthStream(_entries[path].OpenEntryStream(), _entries[path].Size);

    public void Dispose()
    {
        _archive.Dispose();
        _stream.Dispose();
    }
}
