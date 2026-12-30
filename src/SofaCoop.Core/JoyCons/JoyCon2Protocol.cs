using System.Buffers.Binary;

namespace SofaCoop.Core.JoyCons;

/// <summary>
/// Como o Joy-Con do Switch 2 conversa por Bluetooth de baixa energia. Ele não segue o padrão de controles,
/// e por isso o Windows não o reconhece sozinho. Formato documentado em github.com/ndeadly/switch2_controller_research.
/// </summary>
public static class JoyCon2Protocol
{
    public const ushort Nintendo = 0x0553;

    public static readonly Guid Service = new("ab7de9be-89fe-49ad-828f-118f09df7fd0");
    public static readonly Guid Input = new("ab7de9be-89fe-49ad-828f-118f09df7fd2");
    public static readonly Guid Command = new("649d4ac9-8eb7-4e6c-af44-1ea54fe5f005");
    public static readonly Guid Answer = new("c765a961-d9d8-4d36-a20a-5315b111836a");

    private const ushort RightProduct = 0x2066;
    private const ushort LeftProduct = 0x2067;
    private const int ButtonsAt = 4;
    private const int LeftStickAt = 10;
    private const int RightStickAt = 13;

    /// <summary>Só botões e alavanca. Sensor de movimento e mouse gastariam bateria e rádio à toa.</summary>
    private const byte ButtonsAndStick = 0x03;

    /// <param name="data">Dados do fabricante, sem o código da Nintendo.</param>
    /// <param name="side">Qual dos dois é.</param>
    /// <param name="pairing">Verdadeiro com o SYNC apertado. Falso quando ele procura o último aparelho que conhece.</param>
    public static bool TryReadAdvertisement(ReadOnlySpan<byte> data, out JoyConSide side, out bool pairing)
    {
        (side, pairing) = (default, false);
        if (data.Length < 16 || !data[..5].SequenceEqual((ReadOnlySpan<byte>)[0x01, 0x00, 0x03, 0x7E, 0x05])) return false;
        var product = BinaryPrimitives.ReadUInt16LittleEndian(data[5..]);
        if (product is not (LeftProduct or RightProduct)) return false;
        side = product == LeftProduct ? JoyConSide.Left : JoyConSide.Right;
        pairing = data[10..16].IndexOfAnyExcept((byte)0) < 0;
        return true;
    }

    public static bool TryReadReport(JoyConSide side, ReadOnlySpan<byte> report, StickScale stick, out JoyConState state)
    {
        state = default;
        if (report.Length < RightStickAt + 3) return false;
        var bits = BinaryPrimitives.ReadUInt32LittleEndian(report[ButtonsAt..]);
        var left = side == JoyConSide.Left;
        var buttons = left
            ? When(bits, 0x010000, JoyConButtons.Down)
                | When(bits, 0x020000, JoyConButtons.Up)
                | When(bits, 0x040000, JoyConButtons.Right)
                | When(bits, 0x080000, JoyConButtons.Left)
                | When(bits, 0x100000, JoyConButtons.Sr)
                | When(bits, 0x200000, JoyConButtons.Sl)
                | When(bits, 0x400000, JoyConButtons.Shoulder)
                | When(bits, 0x800000, JoyConButtons.Trigger)
                | When(bits, 0x0100, JoyConButtons.Menu)
                | When(bits, 0x0800, JoyConButtons.Stick)
                | When(bits, 0x2000, JoyConButtons.System)
            : When(bits, 0x01, JoyConButtons.Y)
                | When(bits, 0x02, JoyConButtons.X)
                | When(bits, 0x04, JoyConButtons.B)
                | When(bits, 0x08, JoyConButtons.A)
                | When(bits, 0x10, JoyConButtons.Sr)
                | When(bits, 0x20, JoyConButtons.Sl)
                | When(bits, 0x40, JoyConButtons.Shoulder)
                | When(bits, 0x80, JoyConButtons.Trigger)
                | When(bits, 0x0200, JoyConButtons.Menu)
                | When(bits, 0x0400, JoyConButtons.Stick)
                | When(bits, 0x1000, JoyConButtons.System);
        var (x, y) = stick.Read(report.Slice(left ? LeftStickAt : RightStickAt, 3));
        state = new JoyConState(buttons, x, y);
        return true;
    }

    /// <summary>O que mandar logo depois de conectar: tremer para avisar e ligar botões e alavanca.</summary>
    public static IReadOnlyList<byte[]> Greeting { get; } =
    [
        Build(0x0C, 0x02, ButtonsAndStick, 0, 0, 0),
        Build(0x0C, 0x04, ButtonsAndStick, 0, 0, 0),
        Build(0x0A, 0x02, 0x03, 0, 0, 0),
    ];

    /// <param name="player">De 0 a 3. Acende a luz desse jogador e para de piscar.</param>
    public static byte[] Lights(int player) => Build(0x09, 0x07, (byte)(1 << player), 0, 0, 0, 0, 0, 0, 0);

    private static byte[] Build(byte command, byte action, params ReadOnlySpan<byte> data) => [command, 0x91, 0x01, action, 0, (byte)data.Length, 0, 0, .. data];

    private static JoyConButtons When(uint bits, uint bit, JoyConButtons button) => (bits & bit) != 0 ? button : JoyConButtons.None;
}
