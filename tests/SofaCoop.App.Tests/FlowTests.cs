using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SofaCoop.App.Localization;
using SofaCoop.App.Screens;
using SofaCoop.Core;
using SofaCoop.Platform.Files;

namespace SofaCoop.App.Tests;

/// <summary>Fluxos completos sem mouse nem teclado.</summary>
public class FlowTests
{
    [AvaloniaFact]
    public void Instalar_jogar_e_voltar_so_com_controle()
    {
        using var couch = new Couch();
        var before = Snapshot(couch.GamePath);
        void Check(string name)
        {
            couch.CheckReadable();
            couch.Capture(name);
        }

        Check("01-biblioteca");
        couch.Press(PadButtons.A);
        couch.Expect<GameScreen>();
        Check("02-jogo");

        couch.Choose(Texts.InstallCoop);
        couch.Expect<PlanScreen>();
        Check("03-plano");
        couch.Choose(Texts.PlanStart);
        Assert.Equal(Texts.InstalledNow, couch.Expect<GameScreen>().Notice);
        Assert.Equal("do mod", File.ReadAllText(Path.Combine(couch.GamePath, "winhttp.dll")));
        Check("04-instalado");

        couch.Choose(Texts.PlayCoop);
        Assert.NotNull(couch.Expect<PadsScreen>().Missing);
        Check("05-faltam-controles");
        couch.Connect(3);
        couch.Press(PadButtons.X);
        Assert.Null(couch.Expect<PadsScreen>().Missing);
        Check("06-controles");
        couch.Choose(Texts.OpenGame);
        couch.Expect<GameScreen>();
        Assert.Equal(["-applaunch", "999"], Assert.Single(couch.Started).ArgumentList);

        File.WriteAllText(Path.Combine(couch.GamePath, "BepInEx", "LogOutput.log"), "gerado pelo mod");
        couch.Choose(Texts.Restore);
        Assert.Equal(["BepInEx/LogOutput.log"], couch.Expect<RestoreScreen>().Files);
        Check("07-voltar");
        couch.Choose(Texts.RestoreSetAside);
        couch.Expect<GameScreen>();
        Assert.Equal(before, Snapshot(couch.GamePath));
        Check("08-voltou");

        couch.Press(PadButtons.B);
        couch.Expect<LibraryScreen>();
        couch.Press(PadButtons.B);
        couch.Expect<LibraryScreen>();
    }

    [AvaloniaFact]
    public void Erro_explica_e_repete_so_com_controle()
    {
        byte[]? answer = null;
        using var couch = new Couch(_ => answer);
        couch.Press(PadButtons.A);
        couch.Choose(Texts.InstallCoop);
        couch.Choose(Texts.PlanStart);
        var error = couch.Expect<ErrorScreen>();
        Assert.Equal(Texts.Error("NotFound"), (error.What, error.Next));
        couch.CheckReadable();
        couch.Capture("09-erro");

        couch.Choose(Texts.CopyDiagnostics);
        Assert.Contains("[jogo-falso]", couch.Clipboard, StringComparison.Ordinal);
        Assert.DoesNotContain(Environment.UserName, couch.Clipboard, StringComparison.OrdinalIgnoreCase);

        answer = [1, 2, 3];
        couch.Choose(Texts.TryAgain);
        couch.WaitUntil(() => couch.Shell.Current is ErrorScreen e && e.What == Texts.Error("HashMismatch").What);
        couch.Press(PadButtons.B);
        couch.Expect<PlanScreen>();
        Assert.Equal("biblioteca original", File.ReadAllText(Path.Combine(couch.GamePath, "winhttp.dll")));
    }

    [AvaloniaFact]
    public void Jogo_fora_da_Steam_e_apontado_so_com_controle()
    {
        using var couch = new Couch(gameInSteam: false);
        // Jogo que não está neste computador fica depois do que dá para instalar já.
        Assert.Equal(["Lutas Grátis", "Jogo de Teste"], couch.Expect<LibraryScreen>().Games.Select(g => g.Name));
        couch.Press(PadButtons.Right);
        couch.Press(PadButtons.A);
        couch.Expect<GameScreen>();
        couch.Capture("10-nao-encontrado");
        couch.Choose(Texts.PointToFolder);
        couch.Expect<FolderScreen>();
        couch.CheckReadable();
        // Vai direto para perto do jogo: percorrer o disco real do teste não provaria nada.
        couch.Shell.Go(new FolderScreen(couch.Shell, couch.Service.Recipes[0], Path.GetDirectoryName(couch.Box.GamePath)));
        couch.Expect<FolderScreen>();
        couch.MoveTo("jogo");
        couch.Capture("11-pasta");
        couch.Press(PadButtons.A);
        couch.Choose(Texts.FolderUse);
        Assert.Contains(couch.Expect<GameScreen>().Actions, a => a.Text == Texts.InstallCoop);
        Assert.Equal(couch.Box.GamePath, couch.Service.Settings.GameFolders[999]);
    }

    [AvaloniaFact]
    public void Jogo_atualizado_avisa_e_oferece_as_tres_saidas()
    {
        using var couch = new Couch();
        couch.Press(PadButtons.A);
        couch.Choose(Texts.InstallCoop);
        couch.Choose(Texts.PlanStart);
        couch.Expect<GameScreen>();
        couch.SetBuild("200");
        couch.Press(PadButtons.B);
        couch.Press(PadButtons.A);
        var game = couch.Expect<GameScreen>();
        Assert.Equal(Texts.BuildChangedHint, game.Warning);
        Assert.Equal([Texts.PlayAnyway, Texts.LookForUpdate, Texts.Restore, Texts.GoBack], game.Actions.Select(a => a.Text));
        couch.CheckReadable();
        couch.Capture("12-jogo-atualizado");
        Uri? page = null;
        couch.Shell.OpenPage = uri =>
        {
            page = uri;
            return Task.CompletedTask;
        };
        couch.Choose(Texts.LookForUpdate);
        Assert.Equal("https://thunderstore.io/package/AutorDoMod/Tela_Dividida_Local/", page?.AbsoluteUri);
    }

    [AvaloniaFact]
    public void Configuracoes_funcionam_e_sao_lembradas()
    {
        using var couch = new Couch();
        couch.Choose(Texts.Settings);
        couch.Expect<SettingsScreen>();
        couch.CheckReadable();
        couch.Capture("13-configuracoes");
        couch.Choose(Texts.FullScreenOn);
        Assert.False(couch.Service.Settings.FullScreen);
        Assert.Equal(WindowState.Normal, couch.Window.WindowState);
        couch.Choose(Texts.OpenPads);
        couch.Expect<PadsScreen>();
        couch.Press(PadButtons.B);
        couch.Expect<SettingsScreen>();
    }

    [AvaloniaFact]
    public void Progresso_cabe_na_tela()
    {
        using var couch = new Couch();
        using var cancel = new CancellationTokenSource();
        var screen = new ProgressScreen(couch.Shell, Texts.ProgressDownloading, cancel);
        couch.Shell.Go(screen);
        screen.Report(new(Services.InstallStage.Downloading, 0.4));
        couch.Capture("14-progresso");
        couch.Press(PadButtons.B);
        Assert.True(cancel.IsCancellationRequested);
    }

    private static string Snapshot(string folder) => string.Join('\n', Directory
        .EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .Select(p => Directory.Exists(p) ? p : $"{p}={FileHash.Compute(p)}"));
}
