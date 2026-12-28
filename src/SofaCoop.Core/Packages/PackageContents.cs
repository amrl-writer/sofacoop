namespace SofaCoop.Core.Packages;

public sealed record PackageEntry(SafeRelativePath Path, long Length);

/// <summary>Conteúdo de um pacote já conferido por <see cref="ArchivePolicy"/>.</summary>
public interface IPackageContents
{
    IReadOnlyList<PackageEntry> Entries { get; }

    Stream Open(SafeRelativePath path);
}
