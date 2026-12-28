using SofaCoop.Core.Steam;

namespace SofaCoop.Core.Tests;

public class VdfNodeTests
{
    [Fact]
    public void Parse_le_valores_filhos_escapes_e_comentarios()
    {
        var root = VdfNode.Parse("""
            // comentário
            "libraryfolders"
            {
                "0" { "path" "C:\\Jogos\\Steam" "label" "a\"b\n\t" }
            }
            """);
        var library = root["LibraryFolders"]!["0"]!;
        Assert.Equal(@"C:\Jogos\Steam", library["path"]!.Value);
        Assert.Equal("a\"b\n\t", library["label"]!.Value);
        Assert.Null(library["nada"]);
        Assert.Single(root.Children);
    }

    [Theory]
    [InlineData("\"a\" {")]
    [InlineData("\"a\"")]
    [InlineData("\"a")]
    [InlineData("}")]
    [InlineData("a \"b\"")]
    public void Parse_malformado_falha(string text) => Assert.Throws<FormatException>(() => VdfNode.Parse(text));

    [Fact]
    public void Parse_fundo_demais_falha() =>
        Assert.Throws<FormatException>(() => VdfNode.Parse(string.Concat(Enumerable.Repeat("\"a\" {", 10_000))));
}
