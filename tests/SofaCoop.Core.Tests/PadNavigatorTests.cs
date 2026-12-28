namespace SofaCoop.Core.Tests;

public class PadNavigatorTests
{
    private readonly PadNavigator _navigator = new();
    private double _ms = 1000;

    private NavAction? Step(PadButtons buttons, double x = 0, double y = 0, bool active = true, double wait = 16)
    {
        _ms += wait;
        return _navigator.Update([new PadState(0, buttons, x, y)], TimeSpan.FromMilliseconds(_ms), active);
    }

    [Fact]
    public void Aperto_age_uma_vez_e_segurar_A_nao_repete()
    {
        Step(PadButtons.None);
        Assert.Equal(NavAction.Confirm, Step(PadButtons.A));
        Assert.Null(Step(PadButtons.A, wait: 5000));
        Step(PadButtons.None);
        Assert.Equal(NavAction.Back, Step(PadButtons.B));
    }

    [Theory]
    [InlineData(PadButtons.Up, 0, 0, NavAction.Up)]
    [InlineData(PadButtons.Down, 0, 0, NavAction.Down)]
    [InlineData(PadButtons.Left, 0, 0, NavAction.Left)]
    [InlineData(PadButtons.Right, 0, 0, NavAction.Right)]
    [InlineData(PadButtons.None, 1, 0.9, NavAction.Right)]
    [InlineData(PadButtons.None, -1, 0, NavAction.Left)]
    [InlineData(PadButtons.None, 0.5, 0.8, NavAction.Up)]
    [InlineData(PadButtons.None, 0, -0.8, NavAction.Down)]
    public void Direcional_e_analogico_navegam(PadButtons buttons, double x, double y, NavAction expected)
    {
        Step(PadButtons.None);
        Assert.Equal(expected, Step(buttons, x, y));
    }

    [Fact]
    public void Segurar_direcao_repete_depois_de_uma_pausa()
    {
        Step(PadButtons.None);
        Assert.Equal(NavAction.Down, Step(PadButtons.Down));
        Assert.Null(Step(PadButtons.Down, wait: 300));
        Assert.Equal(NavAction.Down, Step(PadButtons.Down, wait: 200));
        Assert.Null(Step(PadButtons.Down, wait: 50));
        Assert.Equal(NavAction.Down, Step(PadButtons.Down, wait: 100));
        Assert.Null(Step(PadButtons.None, x: 0.3));
    }

    [Fact]
    public void Botao_ja_apertado_ou_em_segundo_plano_nao_age()
    {
        Assert.Null(Step(PadButtons.A));
        Assert.Null(Step(PadButtons.A));
        Step(PadButtons.None);
        Assert.Null(Step(PadButtons.A, active: false));
        Assert.Null(Step(PadButtons.A));
    }
}
