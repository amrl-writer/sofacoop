using System.Text.Json.Nodes;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

public class LaunchTests
{
    private static readonly InstanceContext Context = new(2, 3, "gamepad1", new ScreenArea(960, 0, 960, 540), "SALA", "id-photon");

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Tela_e_dividida_sem_sobra_nem_sobreposicao(int players)
    {
        // Largura e altura ímpares, num segundo monitor à esquerda.
        var screen = new ScreenArea(-1367, 5, 1367, 769);
        var areas = InstanceLayout.Split(screen, players);
        Assert.Equal(players, areas.Count);
        Assert.Equal(screen.Width * screen.Height, areas.Sum(a => a.Width * a.Height));
        Assert.All(areas, a => Assert.True(a.X >= screen.X && a.Y >= screen.Y && a.X + a.Width <= screen.X + screen.Width && a.Y + a.Height <= screen.Y + screen.Height));
        foreach (var (a, b) in areas.SelectMany((a, i) => areas.Skip(i + 1).Select(b => (a, b))))
            Assert.False(a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height);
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
        var players = new PlayerRange(2, 4);
        Assert.Equal(["gamepad0", "gamepad2"], InstanceArguments.AssignDevices([0, 2], players));
        Assert.Equal(["gamepad1", "kbm"], InstanceArguments.AssignDevices([1], players));
        Assert.Equal(["kbm", "gamepad0"], InstanceArguments.AssignDevices([], players));
        Assert.Equal(["gamepad1", "kbm", "gamepad0"], InstanceArguments.AssignDevices([1], new PlayerRange(3, 4)));
        Assert.Equal(2, InstanceArguments.AssignDevices([0, 1, 2], new PlayerRange(2, 2)).Count);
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
    [InlineData("""{"kind":"multiInstance"}""", "dual-instance", 4)]
    [InlineData("""{"kind":"multiInstance","arguments":["{cmd}"]}""", "dual-instance", 4)]
    [InlineData("""{"kind":"multiInstance","arguments":["-popupwindow"]}""", "native-splitscreen", 4)]
    [InlineData("""{"kind":"multiInstance","arguments":["-popupwindow"]}""", "dual-instance", 5)]
    [InlineData("""{"kind":"steam","arguments":["-popupwindow"]}""", "dual-instance", 4)]
    public void Receita_de_varias_copias_malfeita_e_recusada(string launch, string mode, int max)
    {
        var json = MultiInstance();
        json["launch"] = JsonNode.Parse(launch);
        json["mode"] = mode;
        json["players"]!["max"] = max;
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
        json["launch"] = JsonNode.Parse("""{"kind":"multiInstance","arguments":["--split-p={player}","--split-id={photonAppId}"]}""");
        return json;
    }
}
