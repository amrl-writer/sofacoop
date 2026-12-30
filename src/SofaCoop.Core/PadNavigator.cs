namespace SofaCoop.Core;

[Flags]
public enum PadButtons
{
    None = 0,
    Up = 0x0001,
    Down = 0x0002,
    Left = 0x0004,
    Right = 0x0008,
    Start = 0x0010,
    Back = 0x0020,
    LeftThumb = 0x0040,
    RightThumb = 0x0080,
    LeftShoulder = 0x0100,
    RightShoulder = 0x0200,
    Guide = 0x0400,
    A = 0x1000,
    B = 0x2000,
    X = 0x4000,
    Y = 0x8000,
}

/// <param name="Slot">De 0 a 3.</param>
/// <param name="StickX">De -1 a 1.</param>
/// <param name="StickY">De -1 a 1, positivo para cima.</param>
/// <param name="PlayStation">Falso para Xbox e compatíveis, que o Windows numera.</param>
public sealed record PadState(int Slot, PadButtons Buttons, double StickX, double StickY, bool PlayStation = false)
{
    /// <summary>O aparelho, que continua o mesmo quando o número muda.</summary>
    public string Id { get; init; } = "";

    /// <summary>De -1 a 1.</summary>
    public double RightX { get; init; }

    /// <summary>De -1 a 1, positivo para cima.</summary>
    public double RightY { get; init; }

    /// <summary>De 0 a 1.</summary>
    public double LeftTrigger { get; init; }

    /// <summary>De 0 a 1.</summary>
    public double RightTrigger { get; init; }
}

/// <summary>Lê os controles conectados. Trocável por outra biblioteca ou por um controle de teste.</summary>
public interface IPadReader
{
    IReadOnlyList<PadState> Read();
}

public enum NavAction
{
    Up,
    Down,
    Left,
    Right,
    Confirm,
    Back,
    PreviousTab,
    NextTab,
}

/// <summary>Transforma o estado dos controles em ações, com repetição ao segurar uma direção.</summary>
public sealed class PadNavigator
{
    private const double StickThreshold = 0.6;
    private static readonly TimeSpan FirstRepeat = TimeSpan.FromMilliseconds(420);
    private static readonly TimeSpan NextRepeat = TimeSpan.FromMilliseconds(130);
    private const PadButtons Directions = PadButtons.Up | PadButtons.Down | PadButtons.Left | PadButtons.Right;

    private PadButtons? _previous;
    private TimeSpan _repeatAt;

    /// <param name="pads">Controles conectados agora. Qualquer um navega.</param>
    /// <param name="now">Relógio monotônico.</param>
    /// <param name="active">Falso quando a janela não está em primeiro plano: acompanha os botões sem agir.</param>
    public NavAction? Update(IReadOnlyList<PadState> pads, TimeSpan now, bool active)
    {
        var current = pads.Aggregate(PadButtons.None, (all, pad) => all | pad.Buttons | FromStick(pad));
        // Botão que já estava apertado ao abrir ou voltar para a janela não conta como aperto novo.
        var pressed = _previous is { } previous ? current & ~previous : PadButtons.None;
        _previous = current;
        if (!active) return null;

        if (pressed.HasFlag(PadButtons.A)) return NavAction.Confirm;
        if (pressed.HasFlag(PadButtons.B)) return NavAction.Back;
        if (pressed.HasFlag(PadButtons.LeftShoulder)) return NavAction.PreviousTab;
        if (pressed.HasFlag(PadButtons.RightShoulder)) return NavAction.NextTab;
        if ((pressed & Directions) != 0)
        {
            _repeatAt = now + FirstRepeat;
            return ToAction(pressed);
        }

        if ((current & Directions) == 0 || now < _repeatAt || _repeatAt == default) return null;
        _repeatAt = now + NextRepeat;
        return ToAction(current);
    }

    private static NavAction ToAction(PadButtons buttons) =>
        buttons.HasFlag(PadButtons.Up) ? NavAction.Up
        : buttons.HasFlag(PadButtons.Down) ? NavAction.Down
        : buttons.HasFlag(PadButtons.Left) ? NavAction.Left
        : NavAction.Right;

    // Só o eixo dominante, para uma diagonal não andar duas vezes.
    private static PadButtons FromStick(PadState pad) =>
        Math.Abs(pad.StickX) > Math.Abs(pad.StickY)
            ? pad.StickX > StickThreshold ? PadButtons.Right : pad.StickX < -StickThreshold ? PadButtons.Left : PadButtons.None
            : pad.StickY > StickThreshold ? PadButtons.Up : pad.StickY < -StickThreshold ? PadButtons.Down : PadButtons.None;
}
