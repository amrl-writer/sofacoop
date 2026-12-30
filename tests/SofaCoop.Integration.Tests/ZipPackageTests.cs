using System.IO.Compression;
using SofaCoop.Core;
using SofaCoop.Core.Packages;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;

namespace SofaCoop.Integration.Tests;

/// <summary>Zips maliciosos, montados pelo próprio teste.</summary>
public class ZipPackageTests
{
    /// <summary>O tar do Windows também escreve 7z.</summary>
    [Fact]
    public void Pacote_7z_e_reconhecido_pelo_conteudo_e_segue_as_mesmas_regras()
    {
        using var box = new Sandbox();
        var file = Path.Combine(box.UserPath, "pacote.zip");
        using var tar = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"), ["--format", "7zip", "-cf", file, "-C", box.GamePath, "dados", "Jogo.exe"]) { CreateNoWindow = true })!;
        tar.WaitForExit();
        Assert.Equal(0, tar.ExitCode);
        using (var package = (SevenZipPackage)ZipPackage.OpenAny(file, FileHash.Compute(file), ArchiveLimits.Default))
        {
            Assert.Equal(["Jogo.exe", "dados/base.pak", "dados/config.ini"], package.Entries.Select(e => e.Path.Value).Order(StringComparer.Ordinal));
            using var reader = new StreamReader(package.Open(SafeRelativePath.Parse("dados/base.pak")));
            Assert.Equal("dados do jogo", reader.ReadToEnd());
            // Travado enquanto está em uso: ninguém troca o conteúdo depois da conferência.
            Assert.Throws<IOException>(() => File.WriteAllText(file, "x"));
        }

        Assert.Throws<HashMismatchException>(() => ZipPackage.OpenAny(file, new string('0', 64), ArchiveLimits.Default));
        Assert.ThrowsAny<Exception>(() => ZipPackage.OpenAny(file, FileHash.Compute(file), ArchiveLimits.Default with { MaxEntries = 1 }));
        // Solto depois da recusa.
        File.Delete(file);
        var zip = box.Zip(("a.txt", "a"));
        using var plain = Assert.IsType<ZipPackage>(ZipPackage.OpenAny(zip, FileHash.Compute(zip), ArchiveLimits.Default));
    }

    [Theory]
    [InlineData("../fora.dll")]
    [InlineData("..\\fora.dll")]
    [InlineData("a/../../fora.dll")]
    [InlineData("C:\\Windows\\x.dll")]
    [InlineData("//servidor/x.dll")]
    [InlineData("mod.dll:oculto")]
    [InlineData("NUL.txt")]
    public void Caminho_perigoso_recusa_o_pacote_inteiro(string name)
    {
        using var box = new Sandbox();
        var zip = box.Zip(("bom.dll", "1"), (name, "2"));
        Assert.Throws<UnsafePathException>(() => box.OpenZip(zip));
    }

    [Fact]
    public void Link_simbolico_unix_recusa()
    {
        using var box = new Sandbox();
        var zip = box.ZipWith(a => a.CreateEntry("link").ExternalAttributes = 0xA1FF << 16);
        Assert.Throws<UnsafeArchiveException>(() => box.OpenZip(zip));
    }

    [Fact]
    public void Bomba_de_compressao_recusa()
    {
        using var box = new Sandbox();
        var zip = box.ZipWith(a =>
        {
            using var stream = a.CreateEntry("zeros.bin", CompressionLevel.SmallestSize).Open();
            var block = new byte[1024 * 1024];
            for (var i = 0; i < 50; i++) stream.Write(block);
        });
        Assert.True(new FileInfo(zip).Length < 200_000);
        Assert.Throws<UnsafeArchiveException>(() => box.OpenZip(zip));
    }

    [Fact]
    public void Tamanho_declarado_menor_que_o_real_nunca_grava_alem_do_declarado()
    {
        using var box = new Sandbox();
        var zip = ZipWithFalseSize(box, declared: 100);
        var (plan, packages) = box.Plan(box.OpenZip(zip), """{"op":"copy","from":"m.bin","to":"m.bin"}""");
        box.Installer().Install(plan, packages, null);
        Assert.Equal(100, new FileInfo(box.At("m.bin")).Length);
    }

    [Fact]
    public void Tamanho_declarado_maior_que_o_real_recusa_e_desfaz()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var zip = ZipWithFalseSize(box, declared: 900_000);
        var (plan, packages) = box.Plan(box.OpenZip(zip), """{"op":"copy","from":"m.bin","to":"m.bin"}""");
        var error = Assert.Throws<InstallException>(() => box.Installer().Install(plan, packages, null));
        Assert.Equal(InstallFailure.PackageCorrupt, error.Failure);
        Assert.Equal(before, box.Snapshot());
    }

    /// <summary>O conteúdo real tem 500 mil bytes; o diretório central do zip diz outra coisa.</summary>
    private static string ZipWithFalseSize(Sandbox box, int declared)
    {
        var zip = box.ZipWith(a =>
        {
            using var stream = a.CreateEntry("m.bin", CompressionLevel.SmallestSize).Open();
            stream.Write(new byte[500_000]);
        });
        var bytes = File.ReadAllBytes(zip);
        var central = bytes.AsSpan().LastIndexOf("PK\u0001\u0002"u8);
        BitConverter.GetBytes(declared).CopyTo(bytes, central + 24);
        File.WriteAllBytes(zip, bytes);
        return zip;
    }

    [Fact]
    public void Hash_diferente_recusa_e_solta_o_arquivo()
    {
        using var box = new Sandbox();
        var zip = box.Zip(("a", "1"));
        Assert.Throws<HashMismatchException>(() => ZipPackage.Open(zip, new string('0', 64), ArchiveLimits.Default));
        File.Delete(zip);
    }

    [Fact]
    public void Arquivo_que_nao_e_zip_recusa()
    {
        using var box = new Sandbox();
        Assert.Throws<InvalidDataException>(() => box.OpenZip(box.At("Jogo.exe")));
    }

    [Fact]
    public void Pacote_aberto_nao_pode_ser_trocado()
    {
        using var box = new Sandbox();
        var zip = box.Zip(("a", "1"));
        box.OpenZip(zip);
        Assert.Throws<IOException>(() => File.WriteAllText(zip, "trocado"));
    }
}
