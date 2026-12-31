using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Launch;

namespace SofaCoop.App.Screens;

/// <summary>O teste automático, da tela de espera até a resposta (ADR 0020). Ninguém precisa apertar nada.</summary>
internal static class SelfTestRun
{
    /// <summary>Logo depois de instalar.</summary>
    public static void Start(Shell shell, GameStatus status) =>
        new ActionCommand(shell, () => StartAsync(shell, status, () => shell.Go(new GameScreen(shell, status.Recipe, Texts.SelfTestPassed)))).Execute(null);

    /// <param name="passed">O que fazer quando o teste passa.</param>
    public static async Task StartAsync(Shell shell, GameStatus status, Action passed)
    {
        var (screen, from) = (shell.FindScreen(), shell.Current);
        shell.Go(new ProgressScreen(shell, Texts.SelfTestTitle, null, Texts.SelfTestHint));
        // Na frente, o launcher cobriria o jogo, e o isolamento deixaria os controles parados.
        shell.Minimize();
        SelfTestEnd? end;
        try
        {
            end = await shell.Service.SelfTestAsync(status, screen);
        }
        catch (ManualDownloadException ex)
        {
            // O mod mudou desde a instalação, e só a pessoa pode baixar.
            shell.Go(new ManualDownloadScreen(shell, status, ex.Package, from, () => StartAsync(shell, status, passed)));
            return;
        }
        finally
        {
            shell.Restore();
        }

        if (end == SelfTestEnd.Passed) passed();
        else
            shell.Go(new GameScreen(shell, status.Recipe, trouble: end switch
            {
                SelfTestEnd.Leaked => Texts.SelfTestLeaked,
                SelfTestEnd.ModFailed => Texts.SelfTestModFailed,
                SelfTestEnd.Unclear => Texts.SelfTestUnclear,
                SelfTestEnd.GameChanged => Texts.PlayOriginalChanged,
                _ => Texts.PlayNeverOpened,
            }));
    }
}
