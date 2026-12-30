namespace SofaCoop.Core.Tests;

public class SeatPadsTests
{
    private static PadState Pad(string id, int slot, PadButtons buttons = PadButtons.None) => new(slot, buttons, 0, 0, PlayStation: !id.StartsWith("xbox", StringComparison.Ordinal)) { Id = id };

    private static IEnumerable<string?> Ids(SeatPads seats, params PadState[] pads) => seats.Match(pads).Select(p => p?.Id);

    [Fact]
    public void Ligar_outro_controle_nao_troca_quem_joga_em_qual_tela()
    {
        var seats = new SeatPads([0, 1]);
        Assert.Equal(["a", "b"], Ids(seats, Pad("a", 0), Pad("b", 1)));
        // Um de Xbox chegou e tomou o número 0.
        Assert.Equal(["a", "b"], Ids(seats, Pad("xbox0", 0, PadButtons.A), Pad("a", 2), Pad("b", 1)));
    }

    [Fact]
    public void Controle_que_caiu_volta_para_o_dono()
    {
        var seats = new SeatPads([0, null, 1]);
        Assert.Equal(["a", null, "b"], Ids(seats, Pad("a", 0), Pad("b", 1), Pad("sobra", 2, PadButtons.B)));
        Assert.Equal([null, null, "b"], Ids(seats, Pad("b", 1, PadButtons.A), Pad("sobra", 2)));
        Assert.Equal(["a", null, "b"], Ids(seats, Pad("a", 0), Pad("b", 1), Pad("sobra", 2)));
    }

    [Fact]
    public void Xbox_que_caiu_so_volta_apertando_um_botao()
    {
        var seats = new SeatPads([0, 1]);
        Assert.Equal(["xbox0", "xbox1"], Ids(seats, Pad("xbox0", 0), Pad("xbox1", 1)));
        Assert.Equal([null, "xbox1"], Ids(seats, Pad("xbox1", 1)));
        // Pode ser outro aparelho no mesmo número.
        Assert.Equal([null, "xbox1"], Ids(seats, Pad("xbox0", 0), Pad("xbox1", 1, PadButtons.A)));
        Assert.Equal(["xbox0", "xbox1"], Ids(seats, Pad("xbox0", 0, PadButtons.A), Pad("xbox1", 1)));
        // Os dois caíram e o segundo apertou primeiro.
        Assert.Equal([null, null], Ids(seats));
        Assert.Equal([null, "xbox1"], Ids(seats, Pad("xbox0", 0), Pad("xbox1", 1, PadButtons.A)));
    }

    [Fact]
    public void Quem_ficou_sem_controle_assume_outro_apertando_um_botao()
    {
        var seats = new SeatPads([0, 1]);
        Assert.Equal(["a", null], Ids(seats, Pad("a", 0)));
        Assert.Equal(["a", null], Ids(seats, Pad("a", 0, PadButtons.A), Pad("novo", 1)));
        Assert.Equal(["a", "novo"], Ids(seats, Pad("a", 0), Pad("novo", 1, PadButtons.A)));
        Assert.Equal(["outro", "novo"], Ids(seats, Pad("novo", 1, PadButtons.A), Pad("outro", 0, PadButtons.Start)));
        // O dono anterior voltou, mas a tela já é de outro.
        Assert.Equal(["outro", "novo"], Ids(seats, Pad("a", 2, PadButtons.A), Pad("novo", 1), Pad("outro", 0)));
    }
}
