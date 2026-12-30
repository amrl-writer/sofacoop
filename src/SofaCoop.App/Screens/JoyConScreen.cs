using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core;
using SofaCoop.Core.JoyCons;

namespace SofaCoop.App.Screens;

/// <summary>Conecta Joy-Cons e deixa cada pessoa escolher como joga, com os mesmos botões do Switch.</summary>
public sealed class JoyConScreen : Screen
{
    private readonly GameStatus? _status;
    private JoyConStatus? _shown;

    /// <param name="status">O jogo que espera, para voltar a ele.</param>
    public JoyConScreen(Shell shell, GameStatus? status) : base(shell)
    {
        _status = status;
        var joyCons = shell.Service.JoyCons;
        joyCons.Searching = true;
        // Fora desta tela, um Joy-Con estranho com SYNC apertado não entra.
        Leaving.Register(() => joyCons.Searching = false);
        Refresh();
    }

    public override string Title => Texts.JoyConTitle;

    /// <summary>O que fazer agora.</summary>
    public IReadOnlyList<string> Steps { get; private set; } = [];

    public IReadOnlyList<PadSlot> Slots { get; private set; } = [];

    /// <summary>Conectados que ainda não escolheram como jogar.</summary>
    public string? Waiting { get; private set; }

    public IReadOnlyList<ScreenAction> Actions { get; private set; } = [];

    public override void Back() => Shell.Go(new PadsScreen(Shell, _status));

    public override void OnPads(IReadOnlyList<PadState> pads) => Refresh();

    private void Refresh()
    {
        var status = Shell.Service.JoyCons.Status;
        if (_shown is { } old && old.Ready == status.Ready && old.Bluetooth == status.Bluetooth && old.Stale == status.Stale && old.Players.SequenceEqual(status.Players) && old.Waiting.SequenceEqual(status.Waiting)) return;
        var newActions = _shown is null || _shown.Ready != status.Ready || _shown.Stale != status.Stale || _shown.Players.Count > 0 != status.Players.Count > 0;
        _shown = status;

        Steps = !status.Ready ? [Texts.JoyConNeedsDriver, Texts.JoyConDriverHint]
            : !status.Bluetooth ? [Texts.JoyConNoBluetooth]
            : [Texts.JoyConSync, Texts.JoyConPair, Texts.JoyConSingle];
        Slots = [.. status.Players.Select((p, i) => new PadSlot(
            p.Slot is { } slot ? Texts.Format(Texts.PadSlot, slot + 1) : Texts.JoyConPreparing,
            p.Missing ? Texts.JoyConMissing : p.Pair ? Texts.JoyConIsPair : NameOf(p.Side), !p.Missing, false, p.Slot ?? i))];
        Waiting = status.Waiting.Count == 0 ? null : Texts.Format(Texts.JoyConWaiting, string.Join(", ", status.Waiting.Select(NameOf)));
        if (newActions)
        {
            Actions =
            [
                .. status.Ready ? Array.Empty<ScreenAction>() : [new(Texts.JoyConInstall, new ActionCommand(Shell, InstallAsync), true)],
                new(_status is null ? Texts.GoBack : Texts.JoyConDone, new ActionCommand(Shell, Back), status.Ready),
                .. status is { Ready: true, Stale: true } ? [new(Texts.JoyConForget, new ActionCommand(Shell, () => Shell.Service.JoyCons.ForgetStaleAsync()), false)] : Array.Empty<ScreenAction>(),
                .. status.Players.Count == 0 ? Array.Empty<ScreenAction>() : [new(Texts.JoyConRegroup, new ActionCommand(Shell, Shell.Service.JoyCons.Regroup), false)],
            ];
            Changed(nameof(Actions));
            Shell.RequestFocus("primary");
        }

        Changed(nameof(Steps));
        Changed(nameof(Slots));
        Changed(nameof(Waiting));
    }

    private static string NameOf(JoyConSide side) => side == JoyConSide.Left ? Texts.JoyConLeft : Texts.JoyConRight;

    private async Task InstallAsync()
    {
        using var cancel = new CancellationTokenSource();
        var progress = new ProgressScreen(Shell, Texts.ProgressDownloading, cancel);
        Shell.Go(progress);
        try
        {
            await Shell.Service.InstallPadDriverAsync(progress.Report, cancel.Token);
        }
        catch (OperationCanceledException)
        {
            // Desistiu no download: volta para cá, não para a tela inicial.
        }
        catch (Exception ex)
        {
            Shell.ShowError(ex, new PadsScreen(Shell, _status), () => Shell.Go(new JoyConScreen(Shell, _status)));
            return;
        }

        Shell.Go(new JoyConScreen(Shell, _status));
    }
}
