namespace SofaCoop.Core.JoyCons;

public enum JoyConSide
{
    Left,
    Right,
}

/// <summary>Botões com o nome escrito no Joy-Con. Os que mudam de nome entre os lados têm um nome só aqui.</summary>
[Flags]
public enum JoyConButtons
{
    None = 0,
    Up = 0x0001,
    Down = 0x0002,
    Left = 0x0004,
    Right = 0x0008,
    A = 0x0010,
    B = 0x0020,
    X = 0x0040,
    Y = 0x0080,

    /// <summary>L ou R.</summary>
    Shoulder = 0x0100,

    /// <summary>ZL ou ZR.</summary>
    Trigger = 0x0200,
    Stick = 0x0400,

    /// <summary>Menos ou mais.</summary>
    Menu = 0x0800,

    /// <summary>Captura ou HOME.</summary>
    System = 0x1000,
    Sl = 0x2000,
    Sr = 0x4000,
}

/// <param name="Buttons">Apertados agora.</param>
/// <param name="StickX">De -1 a 1, com o Joy-Con em pé.</param>
/// <param name="StickY">De -1 a 1, positivo para cima, com o Joy-Con em pé.</param>
public readonly record struct JoyConState(JoyConButtons Buttons, double StickX, double StickY);

/// <summary>O que um controle de Xbox mandaria.</summary>
public readonly record struct GamepadState(PadButtons Buttons, bool LeftTrigger, bool RightTrigger, double LeftX, double LeftY, double RightX, double RightY);

/// <summary>
/// Transforma Joy-Cons num controle de Xbox pela posição dos botões, não pela letra:
/// o de baixo é sempre o A do Xbox, como os jogos de PC esperam.
/// </summary>
public static class JoyConMapper
{
    /// <summary>Um em cada mão. Metade que faltar, por bateria ou distância, conta como solta.</summary>
    public static GamepadState Pair(JoyConState left, JoyConState right) => new(
        When(left, JoyConButtons.Up, PadButtons.Up)
        | When(left, JoyConButtons.Down, PadButtons.Down)
        | When(left, JoyConButtons.Left, PadButtons.Left)
        | When(left, JoyConButtons.Right, PadButtons.Right)
        | When(left, JoyConButtons.Shoulder, PadButtons.LeftShoulder)
        | When(left, JoyConButtons.Stick, PadButtons.LeftThumb)
        | When(left, JoyConButtons.Menu, PadButtons.Back)
        | When(right, JoyConButtons.B, PadButtons.A)
        | When(right, JoyConButtons.A, PadButtons.B)
        | When(right, JoyConButtons.Y, PadButtons.X)
        | When(right, JoyConButtons.X, PadButtons.Y)
        | When(right, JoyConButtons.Shoulder, PadButtons.RightShoulder)
        | When(right, JoyConButtons.Stick, PadButtons.RightThumb)
        | When(right, JoyConButtons.Menu, PadButtons.Start)
        | When(right, JoyConButtons.System, PadButtons.Guide),
        left.Buttons.HasFlag(JoyConButtons.Trigger),
        right.Buttons.HasFlag(JoyConButtons.Trigger),
        left.StickX, left.StickY, right.StickX, right.StickY);

    /// <summary>Um só, deitado, com SL e SR para cima. O esquerdo gira para um lado e o direito para o outro.</summary>
    public static GamepadState Sideways(JoyConSide side, JoyConState one)
    {
        var shared = When(one, JoyConButtons.Sl, PadButtons.LeftShoulder)
            | When(one, JoyConButtons.Sr, PadButtons.RightShoulder)
            | When(one, JoyConButtons.Stick, PadButtons.LeftThumb)
            | When(one, JoyConButtons.Menu, PadButtons.Start)
            | When(one, JoyConButtons.System, PadButtons.Back);
        return side == JoyConSide.Left
            ? new(shared
                | When(one, JoyConButtons.Left, PadButtons.A)
                | When(one, JoyConButtons.Down, PadButtons.B)
                | When(one, JoyConButtons.Up, PadButtons.X)
                | When(one, JoyConButtons.Right, PadButtons.Y),
                one.Buttons.HasFlag(JoyConButtons.Trigger),
                one.Buttons.HasFlag(JoyConButtons.Shoulder),
                -one.StickY, one.StickX, 0, 0)
            : new(shared
                | When(one, JoyConButtons.A, PadButtons.A)
                | When(one, JoyConButtons.X, PadButtons.B)
                | When(one, JoyConButtons.B, PadButtons.X)
                | When(one, JoyConButtons.Y, PadButtons.Y),
                one.Buttons.HasFlag(JoyConButtons.Shoulder),
                one.Buttons.HasFlag(JoyConButtons.Trigger),
                one.StickY, -one.StickX, 0, 0);
    }

    private static PadButtons When(JoyConState state, JoyConButtons button, PadButtons pad) => state.Buttons.HasFlag(button) ? pad : PadButtons.None;
}

/// <summary>
/// Acha o meio e o alcance da alavanca sozinho. A calibração de fábrica fica na memória do controle,
/// e ler essa memória é mais um passo que pode falhar na conexão.
/// </summary>
public sealed class StickScale
{
    private const int FactoryCenter = 2000;

    /// <summary>Mais longe que isto do meio de fábrica, alguém estava segurando a alavanca ao conectar.</summary>
    private const int CenterTolerance = 250;

    /// <summary>Um pouco menos que o curso conhecido (1250), para a borda sempre ser alcançada.</summary>
    private const double StartingReach = 1100;
    private const double DeadZone = 0.12;

    /// <summary>Parada assim por perto de um segundo, está solta. Uma mão sempre treme mais.</summary>
    private const int RestReports = 100;
    private const int RestTremor = 6;
    private const int RestTolerance = 400;

    private readonly double[] _reach = [StartingReach, StartingReach, StartingReach, StartingReach];
    private (int X, int Y)? _center;
    private (int X, int Y) _rest;
    private int _resting;

    /// <param name="packed">Dois valores de 12 bits em três bytes.</param>
    public (double X, double Y) Read(ReadOnlySpan<byte> packed)
    {
        var (x, y) = (packed[0] | ((packed[1] & 0x0F) << 8), (packed[1] >> 4) | (packed[2] << 4));
        // O primeiro relatório pode vir vazio.
        if (x == 0 && y == 0) return (0, 0);
        _center ??= (Near(x), Near(y));
        Settle(x, y);
        var (across, up) = (Scale(x - _center.Value.X, 0), Scale(y - _center.Value.Y, 2));
        var length = Math.Sqrt((across * across) + (up * up));
        if (length < DeadZone) return (0, 0);
        // Começa do zero na saída da folga, para dar para andar devagar.
        var grow = (Math.Min(length, 1) - DeadZone) / (1 - DeadZone) / length;
        return (across * grow, up * grow);
    }

    /// <summary>Quem conectou com a alavanca um pouco torta não pode andar sozinho até reconectar.</summary>
    private void Settle(int x, int y)
    {
        if (Math.Abs(x - _rest.X) > RestTremor || Math.Abs(y - _rest.Y) > RestTremor)
        {
            (_rest, _resting) = ((x, y), 0);
            return;
        }

        if (++_resting == RestReports && Math.Abs(x - FactoryCenter) <= RestTolerance && Math.Abs(y - FactoryCenter) <= RestTolerance) _center = (x, y);
    }

    private static int Near(int value) => Math.Abs(value - FactoryCenter) <= CenterTolerance ? value : FactoryCenter;

    private double Scale(int distance, int axis)
    {
        var index = distance < 0 ? axis : axis + 1;
        _reach[index] = Math.Max(_reach[index], Math.Abs(distance));
        return distance / _reach[index];
    }
}
