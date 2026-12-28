using SofaCoop.Core.Install;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Integration.Tests;

public sealed class SteamTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sofacoop-testes-").FullName;

    private string Steam => Path.Combine(_root, "Steam");
    private string Second => Path.Combine(_root, "Outra Biblioteca");

    public SteamTests()
    {
        Write(Path.Combine(Steam, "steam.exe"), "");
        Write(Path.Combine(Steam, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
                "0" { "path" "{{Escape(Steam)}}" }
                "1" { "path" "Z:\\disco\\removido" }
                "2" { "path" "{{Escape(Second)}}" }
                "3" { "path" "relativo" }
            }
            """);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Acha_o_jogo_em_outra_biblioteca_com_a_build()
    {
        AddGame(Second, 3527290, "PEAK", "4");
        var game = new SteamLibrary(Steam).Find(3527290);
        Assert.Equal(new InstalledGame(3527290, Path.Combine(Second, "steamapps", "common", "PEAK"), "555", true), game);
        Assert.Equal(game, SteamLibrary.FromFolder(game!.Folder + "\\", 3527290));
    }

    [Fact]
    public void Jogo_atualizando_e_marcado_como_incompleto()
    {
        AddGame(Steam, 1, "Jogo", "1026");
        Assert.False(new SteamLibrary(Steam).Find(1)!.FullyInstalled);
    }

    [Fact]
    public void Manifesto_malicioso_cortado_ou_ausente_e_ignorado()
    {
        AddGame(Steam, 1, "../../..", "4");
        Write(Path.Combine(Steam, "steamapps", "appmanifest_2.acf"), "\"AppState\" {");
        var library = new SteamLibrary(Steam);
        Assert.Null(library.Find(1));
        Assert.Null(library.Find(2));
        Assert.Null(library.Find(3));
        Assert.Null(new SteamLibrary(null).Find(1));
    }

    [Fact]
    public void Pasta_apontada_fora_da_Steam_vale_sem_build()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "avulso")).FullName;
        Assert.Equal(new InstalledGame(1, folder, null, true), SteamLibrary.FromFolder(folder, 1));
    }

    [Fact]
    public void Abrir_pela_Steam_usa_lista_de_argumentos_sem_shell()
    {
        using var box = new Sandbox();
        var info = GameLauncher.Prepare(RecipeWith(new LaunchInfo(LaunchKind.Steam)), new GameFolder(box.GamePath), Record(), Steam);
        Assert.Equal(["-applaunch", "999"], info.ArgumentList);
        Assert.Empty(info.Arguments);
        Assert.False(info.UseShellExecute);
        var error = Assert.Throws<LaunchException>(() => GameLauncher.Prepare(RecipeWith(new LaunchInfo(LaunchKind.Steam)), new GameFolder(box.GamePath), Record(), null));
        Assert.Equal(LaunchFailure.SteamNotFound, error.Failure);
    }

    [Fact]
    public void Iniciador_do_mod_so_abre_se_for_o_instalado()
    {
        using var box = new Sandbox();
        var recipe = RecipeWith(new LaunchInfo(LaunchKind.ModLauncher) { Path = Core.SafeRelativePath.Parse("coop.exe") });
        var game = new GameFolder(box.GamePath);
        LaunchFailure Try(InstallRecord record) => Assert.Throws<LaunchException>(() => GameLauncher.Prepare(recipe, game, record, null)).Failure;
        Assert.Equal(LaunchFailure.LauncherMissing, Try(Record()));

        File.Copy(Path.Combine(System.Environment.SystemDirectory, "whoami.exe"), box.At("coop.exe"));
        Assert.Equal(LaunchFailure.LauncherMissing, Try(Record()));
        var record = Record(new FileRecord("coop.exe", FileHash.Compute(box.At("coop.exe")), null, null));
        var info = GameLauncher.Prepare(recipe, game, record, null);
        Assert.Equal(box.GamePath, info.WorkingDirectory);
        info.RedirectStandardOutput = true;
        using (var process = System.Diagnostics.Process.Start(info)!)
        {
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

        File.AppendAllText(box.At("coop.exe"), "x");
        Assert.Equal(LaunchFailure.LauncherChanged, Try(record));
    }

    private static Recipe RecipeWith(LaunchInfo launch)
    {
        using var box = new Sandbox();
        return box.StandardMod().Plan.Recipe with { Launch = launch };
    }

    private static InstallRecord Record(params FileRecord[] files) => new(1, "x", "x", null, DateTimeOffset.UnixEpoch, files, [], []);

    private static string Escape(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

    private static void AddGame(string library, uint id, string folder, string flags)
    {
        Write(Path.Combine(library, "steamapps", $"appmanifest_{id}.acf"),
            $$"""
            "AppState" { "appid" "{{id}}" "StateFlags" "{{flags}}" "installdir" "{{folder}}" "buildid" "555" }
            """);
        Directory.CreateDirectory(Path.Combine(library, "steamapps", "common", folder));
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
