namespace SofaCoop.Core.JoyCons;

/// <summary>
/// Joy-Con do primeiro Switch. O Windows o reconhece como aparelho Bluetooth comum, mas sem a alavanca analógica
/// até alguém pedir o modo completo. Formato documentado em github.com/dekuNukem/Nintendo_Switch_Reverse_Engineering.
/// </summary>
public static class JoyCon1Protocol
{
    private const int Vendor = 0x057E;
    private const int LeftProduct = 0x2006;
    private const int RightProduct = 0x2007;
    private const byte FullReport = 0x30;

    public static bool TryIdentify(int vendorId, int productId, out JoyConSide side)
    {
        side = productId == LeftProduct ? JoyConSide.Left : JoyConSide.Right;
        return vendorId == Vendor && productId is LeftProduct or RightProduct;
    }

    /// <summary>Nome que o Joy-Con mostra ao ser procurado.</summary>
    public static bool IsName(string? name) => name is "Joy-Con (L)" or "Joy-Con (R)";

    /// <returns>Falso no modo simples e nas respostas a comandos.</returns>
    public static bool TryReadReport(JoyConSide side, ReadOnlySpan<byte> report, StickScale stick, out JoyConState state)
    {
        state = default;
        if (report.Length < 12 || report[0] != FullReport) return false;
        var left = side == JoyConSide.Left;
        var (own, shared) = (report[left ? 5 : 3], report[4]);
        var buttons = (left
            ? When(own, 0x01, JoyConButtons.Down) | When(own, 0x02, JoyConButtons.Up) | When(own, 0x04, JoyConButtons.Right) | When(own, 0x08, JoyConButtons.Left)
                | When(shared, 0x01, JoyConButtons.Menu) | When(shared, 0x08, JoyConButtons.Stick) | When(shared, 0x20, JoyConButtons.System)
            : When(own, 0x01, JoyConButtons.Y) | When(own, 0x02, JoyConButtons.X) | When(own, 0x04, JoyConButtons.B) | When(own, 0x08, JoyConButtons.A)
                | When(shared, 0x02, JoyConButtons.Menu) | When(shared, 0x04, JoyConButtons.Stick) | When(shared, 0x10, JoyConButtons.System))
            | When(own, 0x10, JoyConButtons.Sr) | When(own, 0x20, JoyConButtons.Sl) | When(own, 0x40, JoyConButtons.Shoulder) | When(own, 0x80, JoyConButtons.Trigger);
        var (x, y) = stick.Read(report.Slice(left ? 6 : 9, 3));
        state = new JoyConState(buttons, x, y);
        return true;
    }

    /// <param name="count">Qualquer número que ande a cada comando.</param>
    public static byte[] FullMode(int count) => Build(count, 0x03, FullReport);

    /// <param name="count">Qualquer número que ande a cada comando.</param>
    /// <param name="player">De 0 a 3.</param>
    public static byte[] Lights(int count, int player) => Build(count, 0x30, (byte)(1 << player));

    private static byte[] Build(int count, byte command, byte value)
    {
        var report = new byte[49];
        // Os oito bytes do meio são "sem vibração".
        ReadOnlySpan<byte> start = [0x01, (byte)(count & 0x0F), 0x00, 0x01, 0x40, 0x40, 0x00, 0x01, 0x40, 0x40, command, value];
        start.CopyTo(report);
        return report;
    }

    private static JoyConButtons When(byte bits, int bit, JoyConButtons button) => (bits & bit) != 0 ? button : JoyConButtons.None;
}
