using SofaCoop.App.Localization;
using SofaCoop.App.Services;

namespace SofaCoop.App.Screens;

public sealed class SettingsScreen : Screen
{
    public SettingsScreen(Shell shell, string? notice = null) : base(shell)
    {
        Notice = notice;
        var full = shell.Service.Settings.FullScreen;
        Actions =
        [
            new(full ? Texts.FullScreenOn : Texts.FullScreenOff, new ActionCommand(shell, () =>
            {
                shell.SetFullScreen(!full);
                shell.Go(new SettingsScreen(shell));
            }), true),
            new(Texts.OpenPads, new ActionCommand(shell, () => shell.Go(new PadsScreen(shell, null))), false),
            .. shell.Service.Settings.PhotonAppId is null ? Array.Empty<ScreenAction>() : [new(Texts.PhotonChange, new ActionCommand(shell, () => shell.Go(new PhotonScreen(shell, null))), false)],
            new(Texts.CopyDiagnostics, new ActionCommand(shell, async () =>
            {
                await shell.CopyText(shell.Service.BuildDiagnostics(shell.Pads.Count));
                shell.Go(new SettingsScreen(shell, Texts.Copied));
            }), false),
            new(Texts.OpenDataFolder, new ActionCommand(shell, () => shell.OpenPage(new Uri(shell.Service.DataFolder))), false),
            new(Texts.GoBack, new ActionCommand(shell, Back), false),
            new(Texts.Quit, new ActionCommand(shell, shell.Quit), false),
        ];
    }

    public override string Title => Texts.Settings;

    public string? Notice { get; }

    public string Version => Texts.Format(Texts.AboutVersion, CoopService.Version);

    public IReadOnlyList<ScreenAction> Actions { get; }
}
