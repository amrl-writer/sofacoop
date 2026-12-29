using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Launch;

namespace SofaCoop.App.Screens;

/// <summary>
/// Pede uma vez só o código gratuito da Photon, que junta as cópias na mesma sala.
/// A conta é da pessoa: o launcher abre a página e lê o código copiado.
/// </summary>
public sealed class PhotonScreen : Screen
{
    private static readonly Uri Dashboard = new("https://dashboard.photonengine.com/");
    private readonly GameStatus? _status;

    /// <param name="status">Jogo que vai abrir em seguida. Nulo quando se está só trocando o código.</param>
    public PhotonScreen(Shell shell, GameStatus? status) : base(shell)
    {
        _status = status;
        Actions =
        [
            new(Texts.PhotonOpen, new ActionCommand(shell, () => shell.OpenPage(Dashboard)), true),
            new(Texts.PhotonPaste, new ActionCommand(shell, PasteAsync), false),
            new(Texts.GoBack, new ActionCommand(shell, Back), false),
        ];
    }

    public override string Title => Texts.PhotonTitle;

    public IReadOnlyList<string> Steps { get; } = [Texts.PhotonStep1, Texts.PhotonStep2, Texts.PhotonStep3, Texts.PhotonStep4];

    public string? Problem { get; private set; }

    public IReadOnlyList<ScreenAction> Actions { get; }

    public override void Back() => Shell.Go(_status is null ? new SettingsScreen(Shell) : new GameScreen(Shell, _status.Recipe));

    private async Task PasteAsync()
    {
        // Só lê a área de transferência quando a pessoa manda.
        if (!PhotonAppId.TryParse(await Shell.ReadClipboard(), out var appId))
        {
            Problem = Texts.PhotonInvalid;
            Changed(nameof(Problem));
            return;
        }

        Shell.Service.Settings.PhotonAppId = appId;
        Shell.Service.SaveSettings();
        Shell.Go(_status is null ? new SettingsScreen(Shell, Texts.PhotonSaved) : new PadsScreen(Shell, _status));
    }
}
