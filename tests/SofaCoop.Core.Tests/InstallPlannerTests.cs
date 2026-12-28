using System.Text;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Tests;

public class InstallPlannerTests
{
    private static readonly FakeGame Game = new(("Jogo.exe", "exe"), ("dados/base.pak", "x"), ("cfg.ini", "[a]\nk = 1\n"));

    private static InstallPlan Plan(Recipe recipe, FakePackage package, FakeGame? game = null) =>
        InstallPlanner.Create(recipe, new Dictionary<string, IPackageContents> { ["mod"] = package }, game ?? Game);

    private static PlanProblemKind[] Problems(string operations, FakePackage package, string prepare = "[]", FakeGame? game = null) =>
        Assert.Throws<PlanException>(() => Plan(TestRecipes.WithInstall(operations, prepare), package, game)).Problems.Select(p => p.Kind).ToArray();

    [Fact]
    public void Extract_tira_a_pasta_do_pacote_e_marca_o_que_sobrescreve()
    {
        var plan = Plan(TestRecipes.WithInstall("""[{"op":"extract","from":"Pacote","to":"."}]"""),
            new FakePackage(("Pacote/winhttp.dll", "12"), ("Pacote/cfg.ini", "345"), ("manifest.json", "{}")));
        Assert.Equal(["winhttp.dll", "cfg.ini"], plan.Files.Select(f => f.Path.Value));
        Assert.Equal([false, true], plan.Files.Select(f => f.Overwrites));
        Assert.Equal(5, plan.TotalBytes);
    }

    [Fact]
    public void Extract_da_raiz_e_copy_vao_para_o_destino()
    {
        var plan = Plan(TestRecipes.WithInstall("""[{"op":"extract","from":".","to":"plugins/mod"},{"op":"copy","from":"a.dll","to":"b.dll"}]"""),
            new FakePackage(("a.dll", "1")));
        Assert.Equal(["plugins/mod/a.dll", "b.dll"], plan.Files.Select(f => f.Path.Value));
    }

    [Fact]
    public void Config_edita_o_arquivo_do_jogo_e_o_do_proprio_pacote()
    {
        var plan = Plan(TestRecipes.WithInstall("""
            [{"op":"copy","from":"m.json","to":"m.json"},
             {"op":"writeIni","file":"cfg.ini","section":"a","key":"k","value":"2"},
             {"op":"writeIni","file":"cfg.ini","section":"a","key":"z","value":"3"},
             {"op":"writeJson","file":"m.json","path":["x"],"value":true},
             {"op":"writeIni","file":"novo.ini","section":"s","key":"k","value":"v"}]
            """), new FakePackage(("m.json", """{"y":1}""")));
        string Text(string path) => Encoding.UTF8.GetString(Assert.IsType<GeneratedOrigin>(plan.Files.Single(f => f.Path.Value == path).Origin).Content.Span);
        Assert.Equal("[a]\nk = 2\nz = 3\n", Text("cfg.ini"));
        Assert.Contains("\"x\": true", Text("m.json"), StringComparison.Ordinal);
        Assert.Contains("\"y\": 1", Text("m.json"), StringComparison.Ordinal);
        Assert.Equal("[s]\r\nk = v\r\n", Text("novo.ini"));
    }

    [Fact]
    public void Verificacoes_apontam_arquivo_ausente_e_conflito()
    {
        const string Ok = """[{"op":"copy","from":"a","to":"a"}]""";
        var package = new FakePackage(("a", "1"));
        Assert.Equal([PlanProblemKind.MissingRequiredFile], Problems(Ok, package, """[{"op":"requireFile","path":"falta.dll"}]"""));
        Assert.Equal([PlanProblemKind.ConflictingFile], Problems(Ok, package, """[{"op":"conflictFile","path":"dados","reason":"outro mod"}]"""));
        Assert.Equal([PlanProblemKind.ConflictingFile], Problems(Ok, package, """[{"op":"conflictFile","path":"cfg.ini","reason":"outro mod"}]"""));
        Assert.Equal([PlanProblemKind.MissingRequiredFile], Problems(Ok, package, game: new FakeGame(("outro.exe", ""))));
    }

    [Fact]
    public void Pacote_incoerente_recusa()
    {
        var package = new FakePackage(("a", "1"), ("p/a", "2"), ("steam_api64.dll", "3"));
        Assert.Equal([PlanProblemKind.MissingPackageFile], Problems("""[{"op":"extract","from":"nada","to":"."}]""", package));
        Assert.Equal([PlanProblemKind.MissingPackageFile], Problems("""[{"op":"copy","from":"nada","to":"x"}]""", package));
        Assert.Equal([PlanProblemKind.DuplicateTarget], Problems("""[{"op":"copy","from":"a","to":"x"},{"op":"copy","from":"p/a","to":"X"}]""", package));
        Assert.Equal([PlanProblemKind.PathTypeMismatch], Problems("""[{"op":"copy","from":"a","to":"dados"}]""", package));
        Assert.Equal([PlanProblemKind.PathTypeMismatch], Problems("""[{"op":"copy","from":"a","to":"cfg.ini/x"}]""", package));
        Assert.Equal([PlanProblemKind.PathTypeMismatch], Problems("""[{"op":"copy","from":"a","to":"n"},{"op":"copy","from":"a","to":"n/b/c"}]""", package));
    }

    [Theory]
    [InlineData("Jogo.exe")]
    [InlineData("steam_api64.dll")]
    [InlineData("bin/STEAM_API.dll")]
    public void Nunca_troca_o_executavel_nem_a_biblioteca_da_steam(string target) =>
        Assert.Equal([PlanProblemKind.ProtectedTarget], Problems($$"""[{"op":"copy","from":"a","to":"{{target}}"}]""", new FakePackage(("a", "1"))));

    [Fact]
    public void Config_ilegivel_recusa()
    {
        const string Json = """[{"op":"writeJson","file":"cfg.ini","path":["a"],"value":1}]""";
        Assert.Equal([PlanProblemKind.UnreadableConfig], Problems(Json, new FakePackage(("a", "1"))));
    }

    [Fact]
    public void Backups_vao_para_o_plano_sem_repetir()
    {
        const string Backup = """{"op":"backupPath","root":"localLowAppData","path":"Estudio/Jogo"}""";
        var plan = Plan(TestRecipes.WithInstall($$"""[{"op":"copy","from":"a","to":"a"},{{Backup}}]""", $"[{Backup}]"), new FakePackage(("a", "1")));
        Assert.Single(plan.Backups);
    }

    [Theory]
    [InlineData("10", null, new[] { "10" }, BuildCompatibility.Tested)]
    [InlineData("11", null, new[] { "10" }, BuildCompatibility.Changed)]
    [InlineData("11", "10", new string[0], BuildCompatibility.Changed)]
    [InlineData("10", "10", new string[0], BuildCompatibility.Unknown)]
    [InlineData(null, "10", new[] { "10" }, BuildCompatibility.Unknown)]
    public void GameBuildCheck_compara_as_builds(string? current, string? installed, string[] tested, BuildCompatibility expected)
    {
        var recipe = TestRecipes.Read(TestRecipes.Valid()) with { TestedGameBuilds = tested };
        Assert.Equal(expected, GameBuildCheck.Evaluate(recipe, current, installed));
    }
}
