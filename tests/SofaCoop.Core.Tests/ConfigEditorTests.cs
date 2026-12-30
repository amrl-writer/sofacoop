using System.Text.Json;
using SofaCoop.Core.Install;
using SofaCoop.Core.Planning;

namespace SofaCoop.Core.Tests;

public class ConfigEditorTests
{
    [Theory]
    [InlineData("[A]\nk = 1\n[B]\nk = 2", "2")]
    [InlineData("[b]\r\n K=x=y ", "x=y")]
    [InlineData("k = 1\n[A]\nk = 2\n[B]\n# k", null)]
    [InlineData("", null)]
    public void GetIni_so_le_a_secao_pedida(string text, string? expected) => Assert.Equal(expected, ConfigEditor.GetIni(text, "B", "k"));

    [Theory]
    [InlineData("; nota\r\n[A]\r\nk=1\r\n", "A", "; nota\r\n[A]\r\nk = 9\r\n")]
    [InlineData("[A]\nx = 1\n\n[B]\nk = 2\n", "A", "[A]\nx = 1\nk = 9\n\n[B]\nk = 2\n")]
    [InlineData("[B]\nk = 2\n", "A", "[B]\nk = 2\n\n[A]\nk = 9\n")]
    [InlineData("[A]", "A", "[A]\r\nk = 9\r\n")]
    [InlineData("k = 1\n[A]\nk = 2\n", "", "k = 9\n[A]\nk = 2\n")]
    [InlineData("", "", "k = 9\r\n")]
    public void SetIni_muda_so_o_valor_pedido(string text, string section, string expected) =>
        Assert.Equal(expected, ConfigEditor.SetIni(text, section, "k", "9"));

    [Fact]
    public void SetJson_cria_o_caminho_e_preserva_o_resto()
    {
        var value = JsonDocument.Parse("5").RootElement;
        var result = ConfigEditor.SetJson("""{"a":{"b":1},"nome":"ação"}""", ["a", "c", "d"], value);
        using var parsed = JsonDocument.Parse(result);
        Assert.Equal(5, parsed.RootElement.GetProperty("a").GetProperty("c").GetProperty("d").GetInt32());
        Assert.Equal(1, parsed.RootElement.GetProperty("a").GetProperty("b").GetInt32());
        Assert.Contains("ação", result, StringComparison.Ordinal);
        Assert.Contains("\"x\": 5", ConfigEditor.SetJson("", ["x"], value), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"a":1}""")]
    public void SetJson_estrutura_inesperada_falha(string text) =>
        Assert.Throws<FormatException>(() => ConfigEditor.SetJson(text, ["a", "b"], JsonDocument.Parse("1").RootElement));

    [Fact]
    public void Decode_e_Encode_preservam_a_marca_de_UTF8()
    {
        byte[] original = [0xEF, 0xBB, 0xBF, (byte)'a'];
        Assert.Equal("a", ConfigEditor.Decode(original));
        Assert.Equal([0xEF, 0xBB, 0xBF, (byte)'b'], ConfigEditor.Encode("b", original));
        Assert.Equal([(byte)'b'], ConfigEditor.Encode("b", []));
        Assert.Throws<FormatException>(() => ConfigEditor.Decode([0xFF, 0xFE, 0x41]));
    }

    [Theory]
    [InlineData(null, null, RestoreAction.None)]
    [InlineData(null, "novo", RestoreAction.Delete)]
    [InlineData(null, "outro", RestoreAction.ChangedByUser)]
    [InlineData("velho", "velho", RestoreAction.None)]
    [InlineData("velho", "novo", RestoreAction.RestoreBackup)]
    [InlineData("velho", null, RestoreAction.RestoreBackup)]
    [InlineData("velho", "outro", RestoreAction.ChangedByUser)]
    public void RestoreRules_nunca_apaga_o_que_a_pessoa_mudou(string? original, string? current, RestoreAction expected) =>
        Assert.Equal(expected, RestoreRules.Decide(new FileRecord("a", "novo", original, null), current));
}
