using System.Text.Json.Nodes;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

/// <summary>Uma pasta de jogo por pessoa (ADR 0019).</summary>
public class CopySetupTests
{
    private const string Good = """
        {
          "launcher": "Game/abre.exe", "locks": ["TravaDoJogo"], "aspect": "16:9", "typesName": true,
          "ini": [{ "file": "Game/a.ini", "section": "x", "key": "nome", "value": "Jogador {player} {steamId} {room}" }],
          "files": [{ "root": "roamingAppData", "path": "Jogo/g.xml", "utf16": true, "lines": ["<a>{players}</a>"] }]
        }
        """;

    [Fact]
    public void Receita_com_uma_pasta_por_pessoa_dispensa_argumentos()
    {
        var copies = Read(Good).Launch.Copies!;
        Assert.Equal("Game/abre.exe", copies.Launcher!.Value);
        Assert.Equal(["TravaDoJogo"], copies.Locks);
        Assert.True(copies.TypesName);
        Assert.True(Assert.Single(copies.Files).Utf16);
    }

    [Theory]
    [InlineData("launcher", "\"Game/abre.bat\"")]
    [InlineData("launcher", "\"../abre.exe\"")]
    [InlineData("launcher", "\"C:/Windows/System32/cmd.exe\"")]
    [InlineData("locks", "[\"Global\\\\Trava\"]")]
    [InlineData("locks", "[\"x\"]")]
    [InlineData("aspect", "\"16x9\"")]
    [InlineData("aspect", "\"0:9\"")]
    [InlineData("ini", "[{ \"file\": \"Game/a.dll\", \"section\": \"x\", \"key\": \"k\", \"value\": \"v\" }]")]
    [InlineData("ini", "[{ \"file\": \"../a.ini\", \"section\": \"x\", \"key\": \"k\", \"value\": \"v\" }]")]
    [InlineData("ini", "[{ \"file\": \"a.ini\", \"section\": \"x\", \"key\": \"k\", \"value\": \"v\\n[outra]\" }]")]
    [InlineData("ini", "[{ \"file\": \"a.ini\", \"section\": \"x\", \"key\": \"k\", \"value\": \"{photonAppId}\" }]")]
    [InlineData("files", "[{ \"root\": \"roamingAppData\", \"path\": \"Jogo/a.bat\", \"lines\": [\"x\"] }]")]
    [InlineData("files", "[{ \"root\": \"roamingAppData\", \"path\": \"../../a.xml\", \"lines\": [\"x\"] }]")]
    [InlineData("files", "[{ \"root\": \"game\", \"path\": \"a.xml\", \"lines\": [\"x\"] }]")]
    [InlineData("files", "[{ \"root\": \"localLowAppData\", \"path\": \"a.xml\", \"lines\": [\"x\"] }]")]
    [InlineData("files", "[{ \"root\": \"roamingAppData\", \"path\": \"a.xml\", \"lines\": [\"{cmd}\"] }]")]
    [InlineData("files", "[{ \"root\": \"roamingAppData\", \"path\": \"a.xml\", \"lines\": [\"solta }\"] }]")]
    [InlineData("files", "[{ \"root\": \"roamingAppData\", \"path\": \"a.xml\", \"lines\": [] }]")]
    [InlineData("comando", "\"calc\"")]
    public void Receita_abusiva_e_recusada(string field, string value)
    {
        var copies = JsonNode.Parse(Good)!.AsObject();
        copies[field] = JsonNode.Parse(value);
        Assert.Throws<RecipeException>(() => Read(copies.ToJsonString()));
    }

    /// <summary>Na pasta do jogo, a cópia de segurança seria a do jogo normal.</summary>
    [Theory]
    [InlineData("game", false)]
    [InlineData("documents", false)]
    [InlineData("steamCloud", false)]
    [InlineData("roamingAppData", true)]
    public void Save_protegido_tem_de_ser_o_da_copia(string root, bool valid)
    {
        var json = TestRecipes.Valid();
        json["mode"] = "dual-instance";
        json["launch"] = JsonNode.Parse($$"""{ "kind": "multiInstance", "inputIsolatedOn": "2026-12-30", "copies": {{Good}} }""");
        json["prepare"] = JsonNode.Parse($$"""[{ "op": "backupPath", "root": "{{root}}", "path": "Jogo" }]""");
        Assert.Equal(valid, Record.Exception(() => TestRecipes.Read(json)) is null);
    }

    [Fact]
    public void So_vale_para_varias_copias() => Assert.Throws<RecipeException>(() => Read(Good, "steam"));

    /// <summary>Na pasta do jogo da pessoa, trocar a DLL da Steam continua proibido.</summary>
    [Fact]
    public void Dll_da_steam_so_na_pasta_montada_e_o_executavel_nunca()
    {
        var package = new Dictionary<string, IPackageContents> { ["mod"] = new FakePackage(("steam_api64.dll", "1"), ("Jogo.exe", "2")) };
        var real = TestRecipes.WithInstall("""[{"op":"copy","from":"steam_api64.dll","to":"steam_api64.dll"}]""");
        Assert.Throws<PlanException>(() => InstallPlanner.Create(real, package, new FakeGame(("Jogo.exe", "x"))));
        var folder = new FakeGame(("Jogo.exe", "x"));
        var own = real with { Launch = new LaunchInfo(LaunchKind.MultiInstance) { Copies = new CopySetup() } };
        Assert.Single(InstallPlanner.Create(own, package, folder).Files);
        var game = TestRecipes.WithInstall("""[{"op":"copy","from":"Jogo.exe","to":"Jogo.exe"}]""") with { Launch = own.Launch };
        Assert.Throws<PlanException>(() => InstallPlanner.Create(game, package, folder));
    }

    [Theory]
    [InlineData(0, 0, 680, 728, "16:9", 0, 173, 680, 382)]
    [InlineData(0, 364, 1360, 364, "16:9", 356, 364, 647, 364)]
    [InlineData(10, 20, 300, 200, null, 10, 20, 300, 200)]
    public void Imagem_cabe_no_pedaco_sem_esticar(int x, int y, int width, int height, string? aspect, int fitX, int fitY, int fitWidth, int fitHeight) =>
        Assert.Equal(new ScreenArea(fitX, fitY, fitWidth, fitHeight), InstanceLayout.Fit(new(x, y, width, height), aspect));

    [Fact]
    public void Cada_pessoa_tem_um_numero_de_conta_so_dela() => Assert.Equal(
        ["76561198100000001 1/2", "76561198100000002 2/2"],
        Enumerable.Range(1, 2).Select(p => InstanceArguments.ExpandText("{steamId} {player}/{players}", new(p, 2, "", default, "", null))));

    private static Recipe Read(string copies, string kind = "multiInstance")
    {
        var json = TestRecipes.Valid();
        json["mode"] = kind == "steam" ? "native-splitscreen" : "dual-instance";
        json["launch"] = new JsonObject { ["kind"] = kind, ["copies"] = JsonNode.Parse(copies) };
        if (kind != "steam") json["launch"]!["inputIsolatedOn"] = "2026-12-30";
        return TestRecipes.Read(json);
    }
}
