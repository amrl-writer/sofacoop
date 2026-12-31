using Avalonia.Headless.XUnit;
using SofaCoop.App.Localization;
using SofaCoop.App.Screens;
using SofaCoop.Core;
using SofaCoop.Platform.Steam;

namespace SofaCoop.App.Tests;

/// <summary>O que o launcher diz e faz depois de pedir para a Steam abrir o jogo.</summary>
public class PlayTests
{
    private const string Broken = "[Error  : Unity Log] TypeLoadException: Could not resolve type\n";

    public static TheoryData<PlayEnd, string?, string> Endings => new()
    {
        { PlayEnd.NeverOpened, null, nameof(Texts.PlayNeverOpened) },
        { PlayEnd.Closed, Broken, nameof(Texts.PlayModBroken) },
        { PlayEnd.ClosedEarly, Broken, nameof(Texts.PlayModBroken) },
        { PlayEnd.Closed, null, nameof(Texts.PlayModMissing) },
        { PlayEnd.ClosedEarly, "tudo certo\n", nameof(Texts.PlayClosedEarly) },
        { PlayEnd.Closed, "tudo certo\n", nameof(Texts.ExperimentalHint) },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Endings))]
    public void Ao_fechar_o_jogo_o_launcher_volta_e_explica(PlayEnd end, string? log, string expected)
    {
        using var couch = Installed();
        var (minimized, restored) = (0, 0);
        couch.Shell.Minimize = () => minimized++;
        couch.Shell.Restore = () => restored++;
        Open(couch);
        var opening = couch.Expect<GameScreen>();
        Assert.Equal((1, 0), (minimized, restored));

        if (log is not null) WriteLog(couch, log);
        couch.GameEnd.SetResult(end);
        couch.WaitUntil(() => restored == 1 && couch.Shell.Current != opening);
        var screen = couch.Expect<GameScreen>();
        Assert.Null(screen.Notice);
        Assert.Equal(typeof(Texts).GetProperty(expected)!.GetValue(null), screen.Warning);
        Assert.Equal(expected == nameof(Texts.PlayModBroken), screen.Actions.Any(a => a.Text == Texts.LookForUpdate));
        couch.CheckReadable();
        couch.Capture("30-" + expected);
    }

    [AvaloniaFact]
    public void Save_apagado_pelo_jogo_volta_e_o_launcher_conta()
    {
        using var couch = Installed(prepare: """ "prepare": [{ "op": "backupPath", "root": "localLowAppData", "path": "Estudio", "restoreDeleted": true }],""");
        var save = Path.Combine(couch.Box.UserPath, "Estudio", "save.dat");
        Open(couch);
        couch.WaitUntil(() => couch.Started.Count == 1 && couch.Shell.Current is GameScreen);
        File.Delete(save);
        // O pior caso da tela: aviso comprido, save de volta e todos os botões.
        WriteLog(couch, Broken);
        couch.GameEnd.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Notice == Texts.SaveReturned);
        Assert.Equal("progresso", File.ReadAllText(save));
        couch.CheckReadable();
        couch.Capture("31-save-de-volta");
    }

    [AvaloniaFact]
    public void Save_estragado_volta_pelo_botao_so_com_o_controle()
    {
        using var couch = Installed(prepare: """ "prepare": [{ "op": "backupPath", "root": "localLowAppData", "path": "Estudio" }],""");
        var save = Path.Combine(couch.Box.UserPath, "Estudio", "save.dat");
        File.WriteAllText(save, "estragado");
        couch.Choose(Texts.SavesOpen);
        couch.WaitUntil(() => couch.Shell.Current is SavesScreen);
        couch.CheckReadable();
        couch.Capture("32-recuperar-save");
        couch.Press(PadButtons.A);
        Assert.Equal(Texts.SavesUse, couch.Expect<SavesScreen>().Actions[0].Text);
        couch.CheckReadable();
        couch.Capture("33-confirmar-save");
        couch.Press(PadButtons.B);
        Assert.NotEqual(Texts.SavesUse, couch.Expect<SavesScreen>().Actions[0].Text);
        Assert.Equal("estragado", File.ReadAllText(save));

        couch.Press(PadButtons.A);
        couch.Choose(Texts.SavesUse);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Notice == Texts.SavesDone);
        Assert.Equal("progresso", File.ReadAllText(save));
        couch.CheckReadable();
        couch.Capture("34-save-trocado");
    }

    [AvaloniaFact]
    public void Sem_conseguir_guardar_o_save_o_jogo_nao_abre()
    {
        using var couch = Installed(prepare: """ "prepare": [{ "op": "backupPath", "root": "localLowAppData", "path": "Estudio" }],""");
        using var busy = new FileStream(Path.Combine(couch.Box.UserPath, "Estudio", "save.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Open(couch);
        couch.WaitUntil(() => couch.Shell.Current is ErrorScreen);
        Assert.Empty(couch.Started);
    }

    [AvaloniaFact]
    public void Registro_de_partida_antiga_nao_vale()
    {
        using var couch = Installed();
        WriteLog(couch, "de ontem\n");
        File.SetLastWriteTimeUtc(LogPath(couch), DateTime.UtcNow.AddDays(-1));
        Open(couch);
        couch.GameEnd.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.PlayModMissing);
    }

    [AvaloniaFact]
    public void Quem_mudou_de_tela_enquanto_jogava_continua_onde_esta()
    {
        using var couch = Installed();
        Open(couch);
        couch.Expect<GameScreen>();
        couch.Shell.Home();
        var restored = false;
        couch.Shell.Restore = () => restored = true;
        couch.GameEnd.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => restored);
        couch.Expect<LibraryScreen>();
    }

    [AvaloniaFact]
    public void Partida_antiga_nao_traz_o_launcher_por_cima_da_nova()
    {
        using var couch = Installed();
        var restored = 0;
        couch.Shell.Restore = () => restored++;
        Open(couch);
        var old = couch.GameEnd;
        var current = couch.NextGame();
        Open(couch);
        var opening = couch.Expect<GameScreen>();
        old.SetResult(PlayEnd.NeverOpened);
        // Dá tempo de a vigia antiga agir, se fosse agir.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        couch.WaitUntil(() => clock.ElapsedMilliseconds > 300);
        Assert.Equal(0, restored);
        Assert.Same(opening, couch.Shell.Current);
        current.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => restored == 1);
    }

    [AvaloniaFact]
    public void Jogo_que_abre_depois_do_prazo_ainda_e_acompanhado()
    {
        using var couch = Installed();
        var restored = 0;
        couch.Shell.Restore = () => restored++;
        Open(couch);
        foreach (var _ in Enumerable.Range(0, 2))
        {
            var waiting = couch.GameEnd;
            waiting.SetResult(PlayEnd.NeverOpened);
            couch.WaitUntil(() => couch.GameEnd != waiting);
        }

        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.PlayNeverOpened);
        Assert.Equal(1, restored);
        WriteLog(couch, Broken);
        couch.GameEnd.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.PlayModBroken);
        Assert.Equal(2, restored);
    }

    [AvaloniaFact]
    public void Dll_apagada_pelo_antivirus_e_percebida_antes_de_abrir()
    {
        using var couch = Installed();
        var recipe = couch.Service.Recipes[0];
        File.Delete(Path.Combine(couch.GamePath, couch.Service.GetStatus(recipe).Installed!.Files.First(f => f.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Path));
        Open(couch);
        Assert.Equal(Texts.Error(nameof(LaunchFailure.LauncherMissing)).What, couch.Expect<ErrorScreen>().What);
        Assert.Empty(couch.Started);
    }

    [AvaloniaFact]
    public void Jogo_ja_aberto_nao_abre_de_novo()
    {
        using var couch = Installed();
        couch.Box.Environment.OnlyRunning = "Jogo.exe";
        Open(couch);
        Assert.Equal(Texts.Error(nameof(LaunchFailure.AlreadyOpen)).What, couch.Expect<ErrorScreen>().What);
        Assert.Empty(couch.Started);
    }

    [AvaloniaFact]
    public void Steam_aberta_sem_conta_avisa_em_vez_de_pedir_o_jogo()
    {
        using var couch = Installed();
        couch.Box.Environment.OnlyRunning = "steam.exe";
        couch.Box.Environment.SteamSignedIn = false;
        Open(couch);
        Assert.Equal(Texts.Error(nameof(LaunchFailure.SteamSignedOut)).What, couch.Expect<ErrorScreen>().What);
        Assert.DoesNotContain(couch.Started, s => s.ArgumentList.Contains("-applaunch"));
    }

    [AvaloniaFact]
    public void Diagnostico_guarda_a_falha_do_comeco_de_uma_partida_longa()
    {
        using var couch = Installed();
        WriteLog(couch, Broken + string.Concat(Enumerable.Range(0, 1000).Select(i => $"linha {i}\n")));
        var text = couch.Service.BuildDiagnostics(0);
        Assert.Contains("TypeLoadException", text, StringComparison.Ordinal);
        Assert.Contains("linha 999", text, StringComparison.Ordinal);
        Assert.DoesNotContain("linha 500", text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void Divisao_da_tela_escolhida_vai_para_a_configuracao_do_mod()
    {
        using var couch = Installed("""{ "kind": "steam", "layout": { "file": "BepInEx/config/mod.cfg", "section": "Layout", "key": "SplitMode", "standard": "SideBySide", "alternate": "TopBottom" } }""");
        var config = Path.Combine(couch.GamePath, "BepInEx", "config", "mod.cfg");
        string Label(string layout) => Texts.Format(Texts.LayoutChoice, layout);

        // Sem escolha, o arquivo do mod fica como está.
        Open(couch);
        Assert.False(File.Exists(config));
        couch.GameEnd.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Notice is null);
        couch.NextGame();

        couch.Choose(Texts.PlayCoop);
        couch.Choose(Label(Texts.LayoutSideBySide));
        Assert.Equal(Label(Texts.LayoutStacked), couch.Expect<PadsScreen>().LayoutLabel);
        couch.CheckReadable();
        couch.Capture("31-divisao-da-tela");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllText(config, "[Layout]\nSplitMode = SideBySide\nHud = 1\n");
        couch.Choose(Texts.OpenGame);
        Assert.Equal("[Layout]\nSplitMode = TopBottom\nHud = 1\n", File.ReadAllText(config));
        Assert.Equal(2, couch.Started.Count);
        Assert.Equal(Core.Launch.SplitLayout.Alternate, Services.AppSettings.Load(Path.Combine(couch.Box.StatePath, "dados", "settings.json")).Layouts["jogo-falso"]);
    }

    [AvaloniaFact]
    public void Configuracao_ilegivel_do_mod_nao_impede_de_jogar()
    {
        using var couch = Installed("""{ "kind": "steam", "layout": { "file": "BepInEx/config/mod.cfg", "section": "Layout", "key": "SplitMode", "standard": "a", "alternate": "b" } }""");
        var config = Path.Combine(couch.GamePath, "BepInEx", "config", "mod.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllBytes(config, [0xFF, 0xFE, 0x41]);
        couch.Service.Settings.Layouts["jogo-falso"] = Core.Launch.SplitLayout.Alternate;
        Open(couch);
        Assert.Single(couch.Started);
        Assert.Equal([0xFF, 0xFE, 0x41], File.ReadAllBytes(config));
        Assert.Contains("divisão da tela não foi gravada (FormatException)", couch.Service.BuildDiagnostics(0), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void Pasta_de_configuracao_que_e_um_atalho_nao_e_seguida_e_o_jogo_abre()
    {
        using var couch = Installed(LayoutLaunch);
        var outside = Directory.CreateDirectory(Path.Combine(couch.Box.StatePath, "fora")).FullName;
        var link = Path.Combine(couch.GamePath, "BepInEx", "config");
        Assert.True(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, outside]) { CreateNoWindow = true })!.WaitForExit(5000));
        Assert.True(Directory.Exists(link));
        try
        {
            couch.Service.Settings.Layouts["jogo-falso"] = Core.Launch.SplitLayout.Alternate;
            Open(couch);
            Assert.Single(couch.Started);
            Assert.Empty(Directory.EnumerateFileSystemEntries(outside));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [AvaloniaFact]
    public void Divisao_ja_posta_a_mao_aparece_no_botao()
    {
        using var couch = Installed(LayoutLaunch);
        var config = Path.Combine(couch.GamePath, "BepInEx", "config", "mod.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        File.WriteAllText(config, "[Layout]\nSplitMode = TopBottom\n");
        couch.Choose(Texts.PlayCoop);
        couch.Choose(Texts.Format(Texts.LayoutChoice, Texts.LayoutStacked));
        Assert.Equal(Core.Launch.SplitLayout.Standard, couch.Service.Settings.Layouts["jogo-falso"]);
    }

    [Fact]
    public void Preferencias_com_listas_nulas_nao_quebram()
    {
        using var box = new Integration.Tests.Sandbox();
        var path = Path.Combine(Directory.CreateDirectory(box.StatePath).FullName, "settings.json");
        File.WriteAllText(path, """{ "Layouts": null, "GameFolders": null }""");
        var settings = Services.AppSettings.Load(path);
        Assert.Empty(settings.Layouts);
        Assert.Empty(settings.GameFolders);
    }

    private const string LayoutLaunch = """{ "kind": "steam", "layout": { "file": "BepInEx/config/mod.cfg", "section": "Layout", "key": "SplitMode", "standard": "SideBySide", "alternate": "TopBottom" } }""";

    private static Couch Installed(string launch = """{ "kind": "steam" }""", string prepare = "")
    {
        var couch = new Couch(launch: launch, extraRecipeField: prepare);
        couch.Press(PadButtons.A);
        couch.Choose(Texts.InstallCoop);
        couch.Choose(Texts.PlanStart);
        couch.Expect<GameScreen>();
        return couch;
    }

    private static void Open(Couch couch)
    {
        couch.Connect(2);
        couch.Choose(Texts.PlayCoop);
        couch.Choose(Texts.OpenGame);
    }

    private static string LogPath(Couch couch) => Path.Combine(couch.GamePath, "BepInEx", "LogOutput.log");

    internal static void WriteLog(Couch couch, string text) => File.WriteAllText(LogPath(couch), text);
}
