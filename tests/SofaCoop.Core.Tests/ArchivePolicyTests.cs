using SofaCoop.Core.Packages;

namespace SofaCoop.Core.Tests;

public class ArchivePolicyTests
{
    private static readonly ArchiveLimits Small = new(3, 100L * 1024 * 1024, 200);

    private static RawArchiveEntry Entry(string name, long length = 10, long compressed = 10, int mode = 0) =>
        new(name, length, compressed, mode << 16);

    [Fact]
    public void Check_aceita_arquivos_e_ignora_pastas()
    {
        var files = ArchivePolicy.Check([Entry("a/", 0), Entry("a/b.dll"), Entry("c.txt", mode: 0x81A4)], Small);
        Assert.Equal(["a/b.dll", "c.txt"], files.Select(f => f.Path.Value));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("C:/x")]
    [InlineData("a/NUL")]
    [InlineData("a:b")]
    public void Check_caminho_perigoso_recusa(string name) =>
        Assert.Throws<UnsafePathException>(() => ArchivePolicy.Check([Entry(name)], Small));

    [Fact]
    public void Check_bomba_link_repetido_ou_excesso_recusa()
    {
        const long Mb = 1024 * 1024;
        RawArchiveEntry[][] bad =
        [
            [Entry("a"), Entry("b"), Entry("c"), Entry("d")],
            [Entry("a", 60 * Mb, 60 * Mb), Entry("b", 60 * Mb, 60 * Mb)],
            [Entry("a", 50 * Mb, 1024)],
            [Entry("a", 50 * Mb, 0)],
            [Entry("a", -1)],
            [Entry("a", mode: 0xA1FF)],
            [Entry("a.dll"), Entry("A.DLL")],
            [Entry("pasta/", 5)],
        ];
        Assert.All(bad, entries => Assert.Throws<UnsafeArchiveException>(() => ArchivePolicy.Check(entries, Small)));
    }

    [Fact]
    public void Check_texto_pequeno_muito_repetitivo_aceita() =>
        Assert.Single(ArchivePolicy.Check([Entry("log.txt", 500_000, 600)], Small));
}
