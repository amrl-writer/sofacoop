namespace SofaCoop.Core.Tests;

public class PlayStationTests
{
    private const int DualShock4 = 0x09CC;
    private const int DualSense = 0x0CE6;

    /// <summary>Monta um relatório com a alavanca e os dois bytes de botões nos lugares que o fabricante usa.</summary>
    private static byte[] Report(byte id, int stick, int buttons, byte x = 128, byte y = 128, byte face = 8, byte shoulder = 0)
    {
        var report = new byte[78];
        report[0] = id;
        (report[stick], report[stick + 1], report[buttons], report[buttons + 1]) = (x, y, face, shoulder);
        return report;
    }

    [Theory]
    [InlineData(DualSense, false, 0x01, 1, 8, 5)]
    [InlineData(DualSense, true, 0x01, 1, 5, 8)]
    [InlineData(DualSense, true, 0x31, 2, 9, 6)]
    [InlineData(DualShock4, false, 0x01, 1, 5, 8)]
    [InlineData(DualShock4, true, 0x01, 1, 5, 8)]
    [InlineData(DualShock4, true, 0x11, 3, 7, 10)]
    public void Cada_formato_e_lido_no_lugar_certo(int product, bool bluetooth, byte id, int stick, int buttons, int triggers)
    {
        var report = Report(id, stick, buttons, 255, 0, 0x20 | 2, 0x20);
        (report[stick + 2], report[stick + 3], report[triggers], report[triggers + 1]) = (1, 255, 255, 51);
        Assert.True(PlayStationReport.TryRead(product, bluetooth, report, out var pad));
        Assert.Equal(PadButtons.A | PadButtons.Right | PadButtons.Start, pad.Buttons);
        Assert.Equal((1.0, 1.0), (pad.StickX, pad.StickY)); // 0 no controle é para cima.
        Assert.Equal((-1.0, -1.0), (pad.RightX, pad.RightY));
        Assert.Equal((1.0, 0.2), (pad.LeftTrigger, pad.RightTrigger));
        Assert.True(pad.PlayStation);

        Assert.True(PlayStationReport.TryRead(product, bluetooth, Report(id, stick, buttons), out pad));
        Assert.Equal((PadButtons.None, 0.0, 0.0), (pad.Buttons, pad.StickX, Math.Abs(pad.StickY)));
    }

    [Theory]
    [InlineData(0x10, 0, PadButtons.X)]
    [InlineData(0x20, 0, PadButtons.A)]
    [InlineData(0x40, 0, PadButtons.B)]
    [InlineData(0x80, 0, PadButtons.Y)]
    [InlineData(0, 0x01, PadButtons.LeftShoulder)]
    [InlineData(0, 0x02, PadButtons.RightShoulder)]
    [InlineData(0, 0x10, PadButtons.Back)]
    [InlineData(0, 0x20, PadButtons.Start)]
    [InlineData(0, 0x40, PadButtons.LeftThumb)]
    [InlineData(0, 0x80, PadButtons.RightThumb)]
    public void Botoes_valem_o_mesmo_que_no_controle_de_Xbox(byte face, byte shoulder, PadButtons expected)
    {
        Assert.True(PlayStationReport.TryRead(DualSense, false, Report(1, 1, 8, face: (byte)(face | 8), shoulder: shoulder), out var pad));
        Assert.Equal(expected, pad.Buttons);
    }

    [Theory]
    [InlineData(0, PadButtons.Up)]
    [InlineData(1, PadButtons.Up | PadButtons.Right)]
    [InlineData(2, PadButtons.Right)]
    [InlineData(3, PadButtons.Right | PadButtons.Down)]
    [InlineData(4, PadButtons.Down)]
    [InlineData(5, PadButtons.Down | PadButtons.Left)]
    [InlineData(6, PadButtons.Left)]
    [InlineData(7, PadButtons.Left | PadButtons.Up)]
    [InlineData(8, PadButtons.None)]
    [InlineData(15, PadButtons.None)]
    public void Direcional(byte hat, PadButtons expected)
    {
        Assert.True(PlayStationReport.TryRead(DualShock4, true, Report(1, 1, 5, face: hat), out var pad));
        Assert.Equal(expected, pad.Buttons);
    }

    [Fact]
    public void Relatorio_estranho_ou_cortado_nao_vira_botao()
    {
        Assert.False(PlayStationReport.TryRead(DualSense, true, [], out _));
        Assert.False(PlayStationReport.TryRead(DualSense, true, new byte[] { 0x02, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, out _));
        Assert.False(PlayStationReport.TryRead(DualSense, false, new byte[] { 0x31, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, out _));
        for (var length = 1; length < 10; length++)
            Assert.False(PlayStationReport.TryRead(DualSense, false, Report(1, 1, 8).AsSpan(0, length), out _));
    }

    [Fact]
    public void Numeros_nao_se_repetem_nem_trocam_com_o_controle_ligado()
    {
        static PadState Pad(int slot = 0) => new(slot, PadButtons.None, 0, 0);
        static int[] Slots(IReadOnlyList<PadState> pads) => [.. pads.Select(p => p.Slot)];
        var slots = new PadSlots();
        Assert.Equal([0, 1], Slots(slots.Merge([], [("a", Pad()), ("b", Pad())])));
        // "a" desligou: "b" continua com o número 1.
        Assert.Equal([1], Slots(slots.Merge([], [("b", Pad())])));
        Assert.Equal([0, 1], Slots(slots.Merge([], [("b", Pad()), ("c", Pad())])));
        // O Windows deu o número 1 a um controle de Xbox: ele manda, e "b" muda.
        Assert.Equal([0, 1, 2], Slots(slots.Merge([Pad(1)], [("b", Pad()), ("c", Pad())])));
        // Cinco controles: o quinto fica de fora.
        Assert.Equal([0, 1, 2, 3], Slots(new PadSlots().Merge([Pad(0), Pad(2)], [("a", Pad()), ("b", Pad()), ("c", Pad())])));
    }
}
