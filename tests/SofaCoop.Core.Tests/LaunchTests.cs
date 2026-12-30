using System.Text.Json.Nodes;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

public class LaunchTests
{
    private static readonly InstanceContext Context = new(2, 3, "gamepad1", new ScreenArea(960, 0, 960, 540), "SALA", "id-photon");

    [Theory]
    [InlineData(2, SplitLayout.Standard)]
    [InlineData(2, SplitLayout.Alternate)]
    [InlineData(3, SplitLayout.Standard)]
    [InlineData(3, SplitLayout.Alternate)]
    [InlineData(4, SplitLayout.Standard)]
    [InlineData(4, SplitLayout.Alternate)]
    public void Tela_e_dividida_sem_sobra_nem_sobreposicao(int players, SplitLayout layout)
    {
        // Largura e altura ímpares, num segundo monitor à esquerda.
        var screen = new ScreenArea(-1367, 5, 1367, 769);
        var areas = InstanceLayout.Split(screen, players, layout);
        Assert.Equal((screen.X, screen.Y), (areas[0].X, areas[0].Y));
        Assert.Equal(players, areas.Count);
        Assert.Equal(screen.Width * screen.Height, areas.Sum(a => a.Width * a.Height));
        Assert.All(areas, a => Assert.True(a.X >= screen.X && a.Y >= screen.Y && a.X + a.Width <= screen.X + screen.Width && a.Y + a.Height <= screen.Y + screen.Height));
        foreach (var (a, b) in areas.SelectMany((a, i) => areas.Skip(i + 1).Select(b => (a, b))))
            Assert.False(a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height);
    }

    [Fact]
    public void Divisao_escolhida_muda_o_formato_das_partes()
    {
        var screen = new ScreenArea(0, 0, 1920, 1080);
        Assert.Equal([new(0, 0, 1920, 540), new(0, 540, 1920, 540)], InstanceLayout.Split(screen, 2, SplitLayout.Alternate));
        Assert.Equal([new(0, 0, 960, 1080), new(960, 0, 960, 540), new(960, 540, 960, 540)], InstanceLayout.Split(screen, 3, SplitLayout.Alternate));
        Assert.Equal(InstanceLayout.Split(screen, 4), InstanceLayout.Split(screen, 4, SplitLayout.Alternate));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Tela_recusa_quantidade_fora_do_limite(int players) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => InstanceLayout.Split(default, players));

    [Fact]
    public void Argumentos_trocam_todos_os_campos()
    {
        string[] input = ["-popupwindow", "-screen-width", "0", "--split-p={player} de {players}", "{device}", "--split-x={x},{y},{width},{height}", "{room}", "{photonAppId}"];
        Assert.All(input, a => Assert.True(InstanceArguments.IsValid(a)));
        Assert.Equal(["-popupwindow", "-screen-width", "0", "--split-p=2 de 3", "gamepad1", "--split-x=960,0,960,540", "SALA", "id-photon"], InstanceArguments.Expand(input, Context));
        Assert.Throws<InvalidOperationException>(() => InstanceArguments.Expand(["{photonAppId}"], Context with { PhotonAppId = null }));
        Assert.Throws<InvalidOperationException>(() => InstanceArguments.Expand(["{outro}"], Context));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{userprofile}")]
    [InlineData("{player")]
    [InlineData("}")]
    [InlineData("{{player}}")]
    [InlineData("a\" --outro")]
    [InlineData("a\nb")]
    [InlineData("-c")]
    [InlineData("import os")]
    [InlineData("-logFile")]
    [InlineData("C:/fora.txt")]
    [InlineData("--split-x=C:/fora.txt")]
    [InlineData("--split-x=..\\fora")]
    [InlineData("--split-{player}")]
    [InlineData("--split-p={userprofile}")]
    [InlineData("--split-p={player")]
    [InlineData("--split-p=\"")]
    public void Argumento_fora_da_lista_fechada_e_recusado(string argument) => Assert.False(InstanceArguments.IsValid(argument));

    [Fact]
    public void Controles_vao_na_ordem_e_teclado_completa()
    {
        static PadState Xbox(int slot) => new(slot, PadButtons.None, 0, 0);
        static PadState PlayStation(int slot) => new(slot, PadButtons.None, 0, 0, PlayStation: true);
        static (string, int?)[] Assign(int players, params PadState[] pads) => [.. InstanceArguments.AssignDevices(pads, players).Select(d => (d.Device, d.Slot))];

        Assert.Equal([("gamepad0", 0), ("gamepad2", 2)], Assign(2, Xbox(0), Xbox(2)));
        Assert.Equal([("gamepad1", 1), ("kbm", null)], Assign(2, Xbox(1)));
        Assert.Equal([("kbm", null), ("gamepad0", null)], Assign(2));
        // O mod usa a posição na lista quando o número está vazio: gamepad0 seria o mesmo controle do jogador 1.
        Assert.Equal([("gamepad1", 1), ("kbm", null), ("gamepad2", null)], Assign(3, Xbox(1)));
        Assert.Equal([("gamepad0", 0), ("gamepad2", 2), ("kbm", null), ("gamepad3", null)], Assign(4, Xbox(0), Xbox(2)));
        Assert.Equal([("gamepad0", 0), ("gamepad1", 1)], Assign(2, Xbox(0), Xbox(1), Xbox(2)));

        // O jogo conta os de PlayStation a partir de zero, mesmo que o primeiro tenha desligado.
        Assert.Equal([("gamepad0", 1), ("gamepad1", 3)], Assign(2, PlayStation(1), PlayStation(3)));
        // Tipos misturados: só os de Xbox têm número garantido.
        Assert.Equal([("gamepad0", 0), ("kbm", null)], Assign(2, Xbox(0), PlayStation(1)));
    }

    [Theory]
    [InlineData(" 1B4E28BA-2FA1-11D2-883F-0016D3CCA427\r\n", "1b4e28ba-2fa1-11d2-883f-0016d3cca427")]
    [InlineData("App ID: 1b4e28ba-2fa1-11d2-883f-0016d3cca427", null)]
    [InlineData("00000000-0000-0000-0000-000000000000", null)]
    [InlineData("senha", null)]
    [InlineData(null, null)]
    public void Codigo_da_Photon_so_e_aceito_sozinho(string? text, string? expected)
    {
        Assert.Equal(expected is not null, PhotonAppId.TryParse(text, out var id));
        Assert.Equal(expected, id);
    }

    [Fact]
    public void Receita_de_varias_copias_e_lida()
    {
        var recipe = TestRecipes.Read(MultiInstance());
        Assert.True(recipe.Launch.NeedsPhotonAppId);
        Assert.False(TestRecipes.Read(TestRecipes.Valid()).Launch.NeedsPhotonAppId);
    }

    [Theory]
    [InlineData("""{"kind":"multiInstance","inputIsolatedOn":"2026-12-30"}""", "dual-instance", 4)]
    [InlineData("""{"kind":"multiInstance","inputIsolatedOn":"2026-12-30","arguments":["{cmd}"]}""", "dual-instance", 4)]
    [InlineData("""{"kind":"multiInstance","inputIsolatedOn":"2026-12-30","arguments":["-popupwindow"]}""", "native-splitscreen", 4)]
    [InlineData("""{"kind":"multiInstance","inputIsolatedOn":"2026-12-30","arguments":["-popupwindow"]}""", "dual-instance", 5)]
    [InlineData("""{"kind":"steam","arguments":["-popupwindow"]}""", "dual-instance", 4)]
    public void Receita_de_varias_copias_malfeita_e_recusada(string launch, string mode, int max)
    {
        var json = MultiInstance();
        json["launch"] = JsonNode.Parse(launch);
        json["mode"] = mode;
        json["players"]!["max"] = max;
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    /// <summary>Regra do dono: em nenhum jogo o aparelho de um mexe na tela do outro (ADR 0017).</summary>
    [Fact]
    public void Varias_copias_sem_isolamento_medido_so_existem_bloqueadas()
    {
        var json = MultiInstance();
        json["launch"]!.AsObject().Remove("inputIsolatedOn");
        Assert.Contains("inputIsolatedOn", Assert.Throws<RecipeException>(() => TestRecipes.Read(json)).Message, StringComparison.Ordinal);

        json["status"] = "broken";
        json["statusReason"] = "Isolamento não medido.";
        Assert.Equal(RecipeStatus.Broken, TestRecipes.Read(json).Status);
    }

    [Fact]
    public void Isolamento_so_vale_para_varias_copias()
    {
        var json = TestRecipes.Valid();
        json["launch"]!["inputIsolatedOn"] = "2026-12-30";
        Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
    }

    [Fact]
    public void Programa_avulso_e_lido() => Assert.Equal(RecipeCategory.Free, TestRecipes.Read(TestRecipes.Standalone()).Category);

    [Fact]
    public void Programa_avulso_malfeito_e_recusado()
    {
        void Refuse(Action<JsonObject> change)
        {
            var json = TestRecipes.Standalone();
            change(json);
            Assert.Throws<RecipeException>(() => TestRecipes.Read(json));
        }

        Refuse(j => j["game"]!["steamAppId"] = 999);
        Refuse(j => j.Remove("category"));
        Refuse(j => j["launch"] = JsonNode.Parse("""{"kind":"steam"}"""));
        Refuse(j => j["launch"]!["path"] = "outro.exe");
        Refuse(j => j["mode"] = "native-splitscreen");
        var game = TestRecipes.Valid();
        game["category"] = "free";
        Assert.Throws<RecipeException>(() => TestRecipes.Read(game));
    }

    private static JsonObject MultiInstance()
    {
        var json = TestRecipes.Valid();
        json["mode"] = "dual-instance";
        json["launch"] = JsonNode.Parse("""{"kind":"multiInstance","inputIsolatedOn":"2026-12-30","arguments":["--split-p={player}","--split-id={photonAppId}"]}""");
        return json;
    }
}
