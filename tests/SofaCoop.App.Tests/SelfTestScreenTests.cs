using Avalonia.Headless.XUnit;
using SofaCoop.App.Localization;
using SofaCoop.App.Screens;
using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Platform.Steam;

namespace SofaCoop.App.Tests;

/// <summary>O teste automático visto do sofá: roda sozinho, libera a partida ou desfaz tudo (ADR 0020).</summary>
public class SelfTestScreenTests
{
    private const string Copies = """{ "kind": "multiInstance", "inputIsolatedOn": "2026-12-30", "copies": { "aspect": "16:9" }, "selfTest": { "wake": "a", "probe": ["down", "up"] } }""";
    private const string Mod = """{ "kind": "steam", "selfTest": { "arguments": ["-splitscreen-autotest", "-players", "2"], "expect": ["um passou", "acabou"] } }""";

    [AvaloniaFact]
    public void Depois_de_instalar_testa_sozinho_e_so_uma_vez()
    {
        using var couch = CopiesCouch();
        var before = FlowTests.Snapshot(couch.GamePath);
        var (minimized, restored) = (0, 0);
        couch.Shell.Minimize = () => minimized++;
        couch.Shell.Restore = () => restored++;
        var running = new TaskCompletionSource<SelfTestEnd>();
        couch.TestCopies = _ => running.Task;
        Install(couch);
        couch.WaitUntil(() => couch.Tested.Count == 2);
        couch.Expect<ProgressScreen>();
        Assert.Equal((1, 0), (minimized, restored));
        couch.Capture("40-testando");

        // Os saves de quem joga ficam longe do teste.
        var users = Path.Combine(couch.Box.StatePath, "dados", "teste");
        Assert.All(couch.Tested, s => Assert.StartsWith(users, s.Environment["APPDATA"], StringComparison.OrdinalIgnoreCase));
        running.SetResult(SelfTestEnd.Passed);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Notice == Texts.SelfTestPassed);
        Assert.Equal((1, 1), (minimized, restored));
        Assert.False(Directory.Exists(users));
        Assert.Equal(before, FlowTests.Snapshot(couch.GamePath));
        Assert.Equal(Texts.ExperimentalTested, couch.Expect<GameScreen>().Warning);
        couch.CheckReadable();
        couch.Capture("41-teste-passou");

        // Jogar não testa de novo. Só quando o jogo muda.
        couch.Choose(Texts.PlayCoop);
        couch.Expect<PadsScreen>();
        Assert.Equal(2, couch.Tested.Count);
        var recipe = couch.Service.Recipes[0];
        Assert.False(couch.Service.NeedsSelfTest(couch.Service.GetStatus(recipe)));
        couch.SetBuild("101");
        Assert.True(couch.Service.NeedsSelfTest(couch.Service.GetStatus(recipe)));
    }

    [AvaloniaFact]
    public void Controle_que_vaza_desfaz_a_instalacao_e_explica()
    {
        using var couch = CopiesCouch();
        couch.TestCopies = _ => Task.FromResult(SelfTestEnd.Leaked);
        Install(couch);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.SelfTestLeaked);
        Assert.DoesNotContain(couch.Expect<GameScreen>().Actions, a => a.Text == Texts.PlayCoop || a.Text == Texts.PlayAnyway);
        Assert.Null(couch.Service.GetStatus(couch.Service.Recipes[0]).Installed);
        couch.CheckReadable();
        couch.Capture("42-teste-reprovou");
    }

    [AvaloniaFact]
    public void Sem_certeza_libera_mas_avisa()
    {
        using var couch = CopiesCouch();
        couch.TestCopies = _ => Task.FromResult(SelfTestEnd.Unclear);
        Install(couch);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.SelfTestUnclear);
        couch.CheckReadable();
        couch.Choose(Texts.PlayCoop);
        couch.Expect<PadsScreen>();
    }

    [AvaloniaFact]
    public void Falha_ao_abrir_nao_desinstala_e_testa_de_novo_ao_jogar()
    {
        using var couch = CopiesCouch();
        var restored = 0;
        couch.Shell.Restore = () => restored++;
        couch.TestCopies = _ => throw new LaunchException(LaunchFailure.CopyClosed);
        Install(couch);
        Assert.Equal(Texts.Error(nameof(LaunchFailure.CopyClosed)).What, couch.Expect<ErrorScreen>().What);
        Assert.Equal(1, restored);
        var status = couch.Service.GetStatus(couch.Service.Recipes[0]);
        Assert.NotNull(status.Installed);
        Assert.True(couch.Service.NeedsSelfTest(status));
        Assert.False(couch.Service.CopiesOpen);

        // Tentar de novo repete o teste, não a instalação.
        couch.TestCopies = _ => Task.FromResult(SelfTestEnd.Passed);
        couch.Choose(Texts.TryAgain);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Notice == Texts.SelfTestPassed);
        Assert.Equal(4, couch.Tested.Count);
    }

    [AvaloniaTheory]
    [InlineData("um passou\nacabou\n", nameof(Texts.SelfTestPassed))]
    [InlineData("um FALHOU\nacabou\n", nameof(Texts.SelfTestModFailed))]
    [InlineData("[Error  : Unity Log] TypeLoadException: Could not resolve type\n", nameof(Texts.SelfTestModFailed))]
    // Alguém fechou o jogo no meio: não é culpa do mod.
    [InlineData("um passou\n", nameof(Texts.SelfTestUnclear))]
    [InlineData(null, nameof(Texts.SelfTestModFailed))]
    public void Teste_que_vem_no_mod_decide_pelo_registro(string? log, string expected)
    {
        using var couch = new Couch(launch: Mod);
        couch.Box.Environment.OnlyRunning = "steam.exe";
        Install(couch);
        couch.WaitUntil(() => couch.Started.Count == 1);
        Assert.Equal(["-applaunch", "999", "-splitscreen-autotest", "-players", "2"], couch.Started[0].ArgumentList);
        if (log is not null) PlayTests.WriteLog(couch, log);
        couch.GameEnd.SetResult(PlayEnd.Closed);
        var text = (string)typeof(Texts).GetProperty(expected)!.GetValue(null)!;
        couch.WaitUntil(() => couch.Shell.Current is GameScreen g && (g.Notice == text || g.Warning == text));
        Assert.Equal(expected != nameof(Texts.SelfTestModFailed), couch.Service.GetStatus(couch.Service.Recipes[0]).Installed is not null);
    }

    /// <summary>Este teste roda no save de verdade, e ninguém jogou.</summary>
    [AvaloniaFact]
    public void Save_mexido_pelo_teste_do_mod_volta_inteiro()
    {
        using var couch = new Couch(launch: Mod, extraRecipeField: """ "prepare": [{ "op": "backupPath", "root": "localLowAppData", "path": "Estudio" }],""");
        couch.Box.Environment.OnlyRunning = "steam.exe";
        var save = Path.Combine(couch.Box.UserPath, "Estudio", "save.dat");
        Install(couch);
        couch.WaitUntil(() => couch.Started.Count == 1);
        File.WriteAllText(save, "o teste gravou por cima");
        PlayTests.WriteLog(couch, "um passou\nacabou\n");
        couch.GameEnd.SetResult(PlayEnd.Closed);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Notice == Texts.SelfTestPassed);
        Assert.Equal("progresso", File.ReadAllText(save));
    }

    [AvaloniaFact]
    public void Pc_lento_nao_perde_o_mod()
    {
        using var couch = new Couch(launch: Mod, modTest: TimeSpan.FromSeconds(3));
        couch.Box.Environment.OnlyRunning = "steam.exe";
        Install(couch);
        couch.WaitUntil(() => couch.Started.Count == 1);
        PlayTests.WriteLog(couch, "um passou\n");
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.SelfTestUnclear);
        Assert.Single(couch.Closed);
        Assert.NotNull(couch.Service.GetStatus(couch.Service.Recipes[0]).Installed);
    }

    [AvaloniaFact]
    public void Jogo_da_steam_mudado_pelo_teste_avisa_e_nao_aprova()
    {
        using var couch = CopiesCouch();
        couch.TestCopies = _ =>
        {
            File.AppendAllText(Path.Combine(couch.GamePath, "Jogo.exe"), "mexido");
            return Task.FromResult(SelfTestEnd.Passed);
        };
        Install(couch);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.PlayOriginalChanged);
        Assert.True(couch.Service.NeedsSelfTest(couch.Service.GetStatus(couch.Service.Recipes[0])));
    }

    [AvaloniaFact]
    public void Teste_do_mod_que_trava_e_encerrado()
    {
        using var couch = new Couch(launch: Mod, modTest: TimeSpan.FromMilliseconds(300));
        couch.Box.Environment.OnlyRunning = "steam.exe";
        Install(couch);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.SelfTestModFailed);
        Assert.Equal(Path.Combine(couch.GamePath, "Jogo.exe"), Assert.Single(couch.Closed), ignoreCase: true);
    }

    [AvaloniaFact]
    public void Jogo_que_nem_abriu_nao_culpa_o_mod()
    {
        using var couch = new Couch(launch: Mod);
        couch.Box.Environment.OnlyRunning = "steam.exe";
        Install(couch);
        couch.WaitUntil(() => couch.Started.Count == 1);
        couch.GameEnd.SetResult(PlayEnd.NeverOpened);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.PlayNeverOpened);
        Assert.NotNull(couch.Service.GetStatus(couch.Service.Recipes[0]).Installed);

        // Não prende a pessoa num teste que não abre.
        couch.Choose(Texts.PlayCoop);
        couch.Expect<PadsScreen>();
    }

    private static Couch CopiesCouch()
    {
        var couch = new Couch(mode: "dual-instance", maxPlayers: 2, launch: Copies);
        couch.Box.Environment.OnlyRunning = "steam.exe";
        couch.Connect(2);
        return couch;
    }

    private static void Install(Couch couch)
    {
        couch.Press(PadButtons.A);
        couch.Choose(Texts.InstallCoop);
        couch.Choose(Texts.PlanStart);
    }
}
