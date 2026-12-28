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

    public static ZipPackage Open(string path, string expectedSha256, ArchiveLimits limits)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        ZipArchive? archive = null;
        try
        {
            var actual = FileHash.Compute(stream);
            if (!actual.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase)) throw new HashMismatchException(expectedSha256, actual);
            stream.Position = 0;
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

    private sealed class ExactLengthStream(Stream inner, long declared) : Stream
    {
        private long _read;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var n = inner.Read(buffer);
            _read += n;
            if (_read > declared || (n == 0 && buffer.Length > 0 && _read != declared))
                throw new UnsafeArchiveException("tamanho real diferente do declarado");
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
