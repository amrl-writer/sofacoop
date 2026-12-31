using System.Text.Json.Nodes;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

/// <summary>O teste que o launcher faz sozinho antes da primeira partida (ADR 0020).</summary>
public class SelfTestTests
{
    private const string Copies = """ "inputIsolatedOn": "2026-12-30", "copies": { "aspect": "16:9" } """;

    [Theory]
    // Menu parado: cada um só mexe na própria tela.
    [InlineData(0, 50, 0, 6, 0, SelfTestEnd.Passed)]
    // Os dois mexem na tela do outro.
    [InlineData(0, 50, 50, 6, 0, SelfTestEnd.Leaked)]
    // Vazamento fraco, pouco acima do limite.
    [InlineData(0, 50, ScreenJudge.Moved, 6, 0, SelfTestEnd.Leaked)]
    [InlineData(0, 50, ScreenJudge.Moved - 1, 6, 0, SelfTestEnd.Passed)]
    // Um botão perdido passa; dois, não.
    [InlineData(0, 50, 0, 6, 1, SelfTestEnd.Passed)]
    [InlineData(0, 50, 0, 6, 2, SelfTestEnd.Unclear)]
    // Ninguém responde.
    [InlineData(0, 0, 0, 6, 0, SelfTestEnd.Unclear)]
    // Tela com animação leve: o limite sobe junto.
    [InlineData(5, 50, 15, 6, 0, SelfTestEnd.Passed)]
    [InlineData(5, 50, 20, 6, 0, SelfTestEnd.Leaked)]
    // Tela que não para quieta esconderia o vazamento.
    [InlineData(101, 3000, 0, 6, 0, SelfTestEnd.Unclear)]
    [InlineData(0, 0, 0, 0, 0, SelfTestEnd.Unclear)]
    public void Decide_pelas_telas(int idle, int own, int other, int presses, int missed, SelfTestEnd expected)
    {
        var all = Enumerable.Range(0, 2).SelectMany(player => Enumerable.Range(0, presses).Select(i =>
        {
            var mine = i < missed ? 0 : own;
            return new TestPress(player, [idle, idle], player == 0 ? [mine, other] : [other, mine]);
        })).ToList();
        Assert.Equal(expected, ScreenJudge.Judge(all, 2));
    }

    [Fact]
    public void Tela_do_outro_mudar_uma_vez_nao_acusa_nem_aprova()
    {
        List<TestPress> presses = [new(0, [0, 0], [50, 50]), new(0, [0, 0], [50, 0]), new(1, [0, 0], [0, 50]), new(1, [0, 0], [0, 50])];
        Assert.Equal(SelfTestEnd.Unclear, ScreenJudge.Judge(presses, 2));
    }

    /// <summary>Um aviso do jogo que aparece num aperto e some em outro.</summary>
    [Fact]
    public void Tela_que_muda_de_vez_em_quando_nao_desinstala_um_jogo_bom()
    {
        var presses = Enumerable.Range(0, 12).Select(i => new TestPress(i / 6, [0, 0], i is 1 or 3 ? [50, 50] : i < 6 ? [50, 0] : [0, 50])).ToList();
        Assert.Equal(SelfTestEnd.Unclear, ScreenJudge.Judge(presses, 2));
    }

    [Fact]
    public void Um_so_que_vaza_ja_reprova()
    {
        List<TestPress> presses = [new(0, [0, 0], [50, 0]), new(0, [0, 0], [50, 0]), new(1, [0, 0], [40, 50]), new(1, [0, 0], [40, 50])];
        Assert.Equal(SelfTestEnd.Leaked, ScreenJudge.Judge(presses, 2));
    }

    [Fact]
    public void Diferenca_ignora_ruido_pequeno()
    {
        Assert.Equal(0, ScreenJudge.Difference([10, 200, 0], [22, 188, 12]));
        Assert.Equal(2, ScreenJudge.Difference([10, 200, 0], [23, 187, 12]));
        Assert.Equal(3, ScreenJudge.Difference([1, 2], [1, 2, 3]));
    }

    [Fact]
    public void Receita_diz_como_testar()
    {
        var screens = Read("multiInstance", """{ "wake": "a", "probe": ["down", "up"] }""", Copies).Launch.SelfTest!;
        Assert.Equal((TestButton.A, (PadButtons)TestButton.Down), (screens.Wake!.Value, PadButtons.Down));
        Assert.Equal(["-splitscreen-autotest"], Read("steam", """{ "arguments": ["-splitscreen-autotest"], "expect": ["passou"] }""").Launch.SelfTest!.Arguments);
    }

    [Theory]
    [InlineData("multiInstance", """{ "wake": "a", "probe": ["down"] }""")]
    [InlineData("multiInstance", """{ "wake": "a", "probe": ["down", "down"] }""")]
    [InlineData("multiInstance", """{ "probe": ["down", "up"] }""")]
    [InlineData("multiInstance", """{ "wake": "guide", "probe": ["down", "up"] }""")]
    [InlineData("multiInstance", """{ "wake": 4096, "probe": ["down", "up"] }""")]
    [InlineData("multiInstance", """{ "arguments": ["-splitscreen-autotest"], "expect": ["passou"] }""")]
    [InlineData("multiInstance", """{ "wake": "a", "probe": ["down", "up"], "arguments": ["-splitscreen-autotest"] }""")]
    [InlineData("steam", """{ "wake": "a", "probe": ["down", "up"] }""")]
    [InlineData("steam", """{ "arguments": [null], "expect": ["passou"] }""")]
    [InlineData("steam", "{}")]
    [InlineData("steam", """{ "arguments": ["-splitscreen-autotest"] }""")]
    [InlineData("steam", """{ "expect": ["passou"] }""")]
    [InlineData("steam", """{ "arguments": ["-splitscreen-autotest \" & calc"], "expect": ["passou"] }""")]
    [InlineData("steam", """{ "arguments": ["-sala", "{room}"], "expect": ["passou"] }""")]
    [InlineData("steam", """{ "arguments": ["-splitscreen-autotest"], "expect": [" "] }""")]
    [InlineData("steam", """{ "arguments": ["-splitscreen-autotest"], "expect": ["a\nb"] }""")]
    [InlineData("steam", """{ "arguments": ["-splitscreen-autotest"], "expect": ["passou"], "comando": "calc" }""")]
    public void Teste_abusivo_e_recusado(string kind, string test) => Assert.Throws<RecipeException>(() => Read(kind, test, kind == "steam" ? null : Copies));

    /// <summary>Sem pasta própria, os botões do teste mexeriam no save de verdade.</summary>
    [Fact]
    public void Apertar_botoes_exige_uma_pasta_por_pessoa() =>
        Assert.Throws<RecipeException>(() => Read("multiInstance", """{ "wake": "a", "probe": ["down", "up"] }""", """ "inputIsolatedOn": "2026-12-30", "arguments": ["-x"] """));

    private static Recipe Read(string kind, string test, string? more = null)
    {
        var json = TestRecipes.Valid();
        if (kind == "multiInstance") json["mode"] = "dual-instance";
        json["launch"] = JsonNode.Parse($$"""{ "kind": "{{kind}}", "selfTest": {{test}}{{(more is null ? "" : "," + more)}} }""");
        return TestRecipes.Read(json);
    }
}
