namespace SofaCoop.Core.Tests;

public class SafeRelativePathTests
{
    [Theory]
    [InlineData("../fora.dll")]
    [InlineData("a/../../fora.dll")]
    [InlineData("a\\..\\..\\fora.dll")]
    [InlineData("./a")]
    [InlineData("/etc/passwd")]
    [InlineData("\\Windows\\x.dll")]
    [InlineData("C:\\Windows\\x.dll")]
    [InlineData("C:x.dll")]
    [InlineData("\\\\servidor\\pasta\\x.dll")]
    [InlineData("\\\\?\\C:\\x.dll")]
    [InlineData("mod.dll:oculto")]
    [InlineData("NUL")]
    [InlineData("a/con.txt")]
    [InlineData("aux .txt")]
    [InlineData("LPT1.log")]
    [InlineData("mod.dll.")]
    [InlineData("mod.dll ")]
    [InlineData("a//b")]
    [InlineData("a\u0000b")]
    [InlineData("a?b")]
    [InlineData("")]
    public void Parse_caminho_perigoso_recusa(string raw) =>
        Assert.Throws<UnsafePathException>(() => SafeRelativePath.Parse(raw));

    [Fact]
    public void Parse_caminho_longo_demais_recusa() =>
        Assert.Throws<UnsafePathException>(() => SafeRelativePath.Parse(new string('a', 241)));

    [Theory]
    [InlineData("BepInEx\\core\\x.dll", "BepInEx/core/x.dll")]
    [InlineData("BepInEx/", "BepInEx")]
    [InlineData("console.txt", "console.txt")]
    [InlineData("a..b/c", "a..b/c")]
    [InlineData(".", "")]
    public void Parse_caminho_valido_normaliza(string raw, string expected) =>
        Assert.Equal(expected, SafeRelativePath.Parse(raw).Value);

    [Fact]
    public void Igualdade_ignora_maiusculas()
    {
        var a = SafeRelativePath.Parse("BepInEx/A.dll");
        var b = SafeRelativePath.Parse("bepinex/a.DLL");
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Append_valida_o_filho()
    {
        Assert.Equal("a/b", SafeRelativePath.Parse("a").Append("b").Value);
        Assert.Equal("b", SafeRelativePath.Root.Append("b").Value);
        Assert.Throws<UnsafePathException>(() => SafeRelativePath.Root.Append(".."));
        Assert.Equal(".", SafeRelativePath.Root.ToString());
        Assert.Equal("a", SafeRelativePath.Parse("a").ToString());
    }
}
