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

    private static Couch Installed()
    {
        var couch = new Couch();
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

    private static void WriteLog(Couch couch, string text) => File.WriteAllText(LogPath(couch), text);
}
