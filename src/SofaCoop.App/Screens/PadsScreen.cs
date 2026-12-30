using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Steam;

namespace SofaCoop.App.Screens;

public sealed record PadSlot(string Name, string State, bool Connected, bool Pressed, int Index);

/// <summary>Mostra quem está com qual controle. Com um jogo, é o último passo antes de abrir.</summary>
public sealed class PadsScreen : Screen
{
    private readonly GameStatus? _status;
    private readonly bool _copies;
    private int _players;
    private int _playStation;

    public PadsScreen(Shell shell, GameStatus? status) : base(shell)
    {
        _status = status;
        _copies = status is { Recipe.Launch.Kind: LaunchKind.MultiInstance };
        _players = status?.Recipe.Players.Min ?? 0;
        MorePlayers = new ActionCommand(shell, () =>
        {
            _players = _players < _status!.Recipe.Players.Max ? _players + 1 : _status.Recipe.Players.Min;
            Changed(nameof(PlayersLabel));
            Changed(nameof(LayoutLabel));
            Describe(Shell.Pads);
        });
        OtherLayout = new ActionCommand(shell, () =>
        {
            Shell.Service.Settings.Layouts[_status!.Recipe.Id] = Layout == SplitLayout.Standard ? SplitLayout.Alternate : SplitLayout.Standard;
            Shell.Service.SaveSettings();
            Changed(nameof(LayoutLabel));
        });
        var joyCon = new ScreenAction(Texts.JoyConTitle, new ActionCommand(shell, () => shell.Go(new JoyConScreen(shell, status))), false);
        Actions = status is null
            ? [new ScreenAction(Texts.GoBack, new ActionCommand(shell, Back), true), joyCon]
            : [new ScreenAction(Texts.OpenGame, new ActionCommand(shell, OpenAsync), true), joyCon, new ScreenAction(Texts.GoBack, new ActionCommand(shell, Back), false)];
        OnPads(shell.Pads);
    }

    public override string Title => Texts.PadsTitle;

    public IReadOnlyList<PadSlot> Slots { get; private set; } = [];

    public string? Missing { get; private set; }

    /// <summary>Quem joga com o quê. Só quando o launcher abre uma cópia por pessoa.</summary>
    public string? Assignment { get; private set; }

    /// <summary>Quantas cópias abrir. A pessoa escolhe: um controle ligado à toa não deve virar mais uma tela.</summary>
    public string? PlayersLabel => _copies ? Texts.Format(Texts.PlayersCount, _players) : null;

    public ActionCommand MorePlayers { get; }

    /// <summary>Só onde o launcher consegue mudar. No PEAK, quem pergunta é o menu do mod; com quatro, é sempre em grade.</summary>
    public string? LayoutLabel => _status is null || _players > 3 || !(_copies || _status.Recipe.Launch.Layout is not null) ? null
        : Texts.Format(Texts.LayoutChoice, (_players, Layout) switch
        {
            (2, SplitLayout.Alternate) => Texts.LayoutStacked,
            (2, _) => Texts.LayoutSideBySide,
            (_, SplitLayout.Alternate) => Texts.LayoutOneLeft,
            _ => Texts.LayoutOneBelow,
        });

    public ActionCommand OtherLayout { get; }

    private SplitLayout Layout => Shell.Service.GetLayout(_status!);

    public IReadOnlyList<ScreenAction> Actions { get; }

    public override void Back() => Shell.Go(_status is null ? new SettingsScreen(Shell) : new GameScreen(Shell, _status.Recipe));

    public override void OnPads(IReadOnlyList<PadState> pads)
    {
        var slots = Enumerable.Range(0, 4).Select(i =>
        {
            var pad = pads.FirstOrDefault(p => p.Slot == i);
            return new PadSlot(Texts.Format(Texts.PadSlot, i + 1), pad is null ? Texts.PadMissing : Texts.PadConnected, pad is not null, pad?.Buttons is not (null or PadButtons.None), i);
        }).ToList();
        // O tipo muda quem joga com o quê, mesmo com os números iguais.
        var playStation = pads.Count(p => p.PlayStation);
        if (slots.SequenceEqual(Slots) && playStation == _playStation) return;
        _playStation = playStation;
        Slots = slots;
        Changed(nameof(Slots));
        Describe(pads);
    }

    private void Describe(IReadOnlyList<PadState> pads)
    {
        if (_status is null) return;
        var xbox = pads.Count(p => !p.PlayStation);
        var usable = _copies && xbox > 0 ? xbox : pads.Count;
        var need = _copies ? _players : _status.Recipe.Players.Min;
        // Só avisa: há controle que o launcher não vê e o jogo vê. Com uma cópia por pessoa, uma delas pode usar teclado e mouse.
        Missing = usable < pads.Count && usable < need ? Texts.PadsMixed
            : _copies && usable + 1 < need ? Texts.Format(Texts.PadsNeedCopies, need, need - 1)
            : !_copies && usable < need ? Texts.Format(Texts.PadsNeed, need)
            : null;
        Assignment = _copies
            ? string.Join("   ", InstanceArguments.AssignDevices(pads, _players).Select((d, i) => Texts.Format(Texts.PlayerUses, i + 1, d.Slot is { } slot ? Texts.Format(Texts.PadSlot, slot + 1) : d.Device == PlayerDevice.Keyboard ? Texts.KeyboardMouse : Texts.OtherPad)))
            : null;
        Changed(nameof(Assignment));
        Changed(nameof(Missing));
    }

    private async Task OpenAsync()
    {
        var opening = new GameScreen(Shell, _status!.Recipe, Texts.Format(Texts.GameOpening, _status.Recipe.Game.Name));
        Task<PlayResult> playing;
        var (pads, screen) = (Shell.Pads, Shell.FindScreen());
        // Copiar os saves pode demorar.
        if (_copies || CoopService.SavesOf(_status.Recipe).Count > 0) Shell.Go(new ProgressScreen(Shell, Texts.ProgressOpening, null, _copies ? Texts.ProgressOpeningHint : null));
        playing = _copies ? await Shell.Service.PlayCopiesAsync(_status!, pads, _players, screen) : await Shell.Service.PlayAsync(_status!);

        var turn = Shell.StartPlaying();
        // Em tela cheia, o launcher ficaria por cima de uma das cópias, ou de uma pergunta da Steam.
        Shell.Minimize();
        Shell.Go(opening);
        _ = ReturnAsync(playing, opening, turn);
    }

    /// <summary>Quem está no sofá não deve precisar do mouse para voltar ao launcher.</summary>
    private async Task ReturnAsync(Task<PlayResult> playing, Screen shown, object turn)
    {
        try
        {
            for (var warned = false; ;)
            {
                var result = await playing;
                if (Shell.Playing != turn) return;
                var opened = result.End != PlayEnd.NeverOpened;
                if (opened || !warned)
                {
                    // O aviso de que o jogo está abrindo já não vale.
                    if (Shell.Current == shown) Shell.Go(shown = new GameScreen(Shell, _status!.Recipe, played: result));
                    Shell.Restore();
                }

                // Uma atualização pode demorar mais que o prazo: continua de olho, sem repetir o aviso.
                if (opened || result.KeepWaiting is null) return;
                (warned, playing) = (true, result.KeepWaiting());
            }
        }
        catch (Exception ex)
        {
            if (Shell.Playing != turn) return;
            Shell.ShowError(ex, new GameScreen(Shell, _status!.Recipe), Shell.Home);
            Shell.Restore();
        }
    }
}
