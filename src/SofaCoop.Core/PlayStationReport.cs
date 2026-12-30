using System.Diagnostics.CodeAnalysis;

namespace SofaCoop.Core;

/// <summary>
/// Traduz o relatório bruto de um DualSense ou DualShock 4. Pura leitura de bytes: quem fala com o Windows é outra camada.
/// </summary>
public static class PlayStationReport
{
    private const int DualShock4 = 0x05C4;
    private const int DualShock4Slim = 0x09CC;
    private const int DualSense = 0x0CE6;
    private const int DualSenseEdge = 0x0DF2;

    public static bool IsSupported(int vendorId, int productId) =>
        vendorId == 0x054C && productId is DualShock4 or DualShock4Slim or DualSense or DualSenseEdge;

    /// <returns>Falso quando o relatório é de outro tipo, como bateria ou resposta de configuração.</returns>
    public static bool TryRead(int productId, bool bluetooth, ReadOnlySpan<byte> report, [NotNullWhen(true)] out PadState? pad)
    {
        pad = null;
        if (report.IsEmpty) return false;

        // Onde ficam as alavancas, os botões e os gatilhos. Por Bluetooth o controle começa no formato
        // simples (0x01) e passa ao completo quando outro programa, como a Steam, pede.
        var dualSense = productId is DualSense or DualSenseEdge;
        (int Stick, int Buttons, int Triggers) at = (report[0], dualSense, bluetooth) switch
        {
            (0x01, true, false) => (1, 8, 5),
            (0x01, _, _) => (1, 5, 8),
            (0x31, true, true) => (2, 9, 6),
            (0x11, false, true) => (3, 7, 10),
            _ => default,
        };
        if (at.Buttons == 0 || report.Length < Math.Max(at.Buttons, at.Triggers) + 2) return false;

        var (face, shoulder) = (report[at.Buttons], report[at.Buttons + 1]);
        var buttons = Direction(face & 0x0F)
            | When(face, 0x10, PadButtons.X)
            | When(face, 0x20, PadButtons.A)
            | When(face, 0x40, PadButtons.B)
            | When(face, 0x80, PadButtons.Y)
            | When(shoulder, 0x01, PadButtons.LeftShoulder)
            | When(shoulder, 0x02, PadButtons.RightShoulder)
            | When(shoulder, 0x10, PadButtons.Back)
            | When(shoulder, 0x20, PadButtons.Start)
            | When(shoulder, 0x40, PadButtons.LeftThumb)
            | When(shoulder, 0x80, PadButtons.RightThumb);
        // O controle conta para baixo.
        pad = new PadState(0, buttons, Axis(report[at.Stick]), -Axis(report[at.Stick + 1]), PlayStation: true)
        {
            RightX = Axis(report[at.Stick + 2]),
            RightY = -Axis(report[at.Stick + 3]),
            LeftTrigger = report[at.Triggers] / 255.0,
            RightTrigger = report[at.Triggers + 1] / 255.0,
        };
        return true;
    }

    private static double Axis(byte value) => Math.Clamp((value - 128) / 127.0, -1, 1);

    private static PadButtons When(byte value, int bit, PadButtons button) => (value & bit) != 0 ? button : PadButtons.None;

    // O direcional vem como posição de relógio: 0 é cima, 2 é direita. 8 é solto.
    private static PadButtons Direction(int hat) => hat switch
    {
        0 => PadButtons.Up,
        1 => PadButtons.Up | PadButtons.Right,
        2 => PadButtons.Right,
        3 => PadButtons.Right | PadButtons.Down,
        4 => PadButtons.Down,
        5 => PadButtons.Down | PadButtons.Left,
        6 => PadButtons.Left,
        7 => PadButtons.Left | PadButtons.Up,
        _ => PadButtons.None,
    };
}
