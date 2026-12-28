using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core;

namespace SofaCoop.App.Screens;

public sealed record PadSlot(string Name, string State, bool Connected, bool Pressed, int Index);

/// <summary>Mostra quem está com qual controle. Com um jogo, é o último passo antes de abrir.</summary>
public sealed class PadsScreen : Screen
{
    private readonly GameStatus? _status;

    public PadsScreen(Shell shell, GameStatus? status) : base(shell)
    {
        _status = status;
        Actions = status is null
            ? [new ScreenAction(Texts.GoBack, new ActionCommand(shell, Back), true)]
            : [new ScreenAction(Texts.OpenGame, new ActionCommand(shell, Open), true), new ScreenAction(Texts.GoBack, new ActionCommand(shell, Back), false)];
        OnPads(shell.Pads);
    }

    public override string Title => Texts.PadsTitle;

    public IReadOnlyList<PadSlot> Slots { get; private set; } = [];

    public string? Missing { get; private set; }

    public IReadOnlyList<ScreenAction> Actions { get; }

    public override void Back() => Shell.Go(_status is null ? new SettingsScreen(Shell) : new GameScreen(Shell, _status.Recipe));

    public override void OnPads(IReadOnlyList<PadState> pads)
    {
        var slots = Enumerable.Range(0, 4).Select(i =>
        {
            var pad = pads.FirstOrDefault(p => p.Slot == i);
            return new PadSlot(Texts.Format(Texts.PadSlot, i + 1), pad is null ? Texts.PadMissing : Texts.PadConnected, pad is not null, pad?.Buttons is not (null or PadButtons.None), i);
        }).ToList();
        if (slots.SequenceEqual(Slots)) return;
        Slots = slots;
        // Só avisa: há controle que o XInput não vê e o jogo vê.
        Missing = _status is not null && pads.Count < _status.Recipe.Players.Min ? Texts.Format(Texts.PadsNeed, _status.Recipe.Players.Min) : null;
        Changed(nameof(Slots));
        Changed(nameof(Missing));
    }

    private void Open()
    {
        Shell.Service.Play(_status!);
        Shell.Go(new GameScreen(Shell, _status!.Recipe, Texts.Format(Texts.GameOpening, _status.Recipe.Game.Name)));
    }
}
