using Avalonia.Headless.XUnit;
using SofaCoop.App.Localization;
using SofaCoop.App.Screens;
using SofaCoop.Core;
using SofaCoop.Core.JoyCons;
using SofaCoop.Platform.JoyCons;

namespace SofaCoop.App.Tests;

public class JoyConScreenTests
{
    private static readonly JoyConStatus Empty = new(true, true, [], []);

    [AvaloniaFact]
    public void Conectar_escolher_e_trocar_so_com_o_controle()
    {
        using var couch = new Couch();
        var screen = Open(couch);
        Assert.True(couch.JoyCons.Searching);
        Assert.Equal(3, screen.Steps.Count);
        couch.CheckReadable();
        couch.Capture("60-joycon-vazio");

        couch.JoyCons.Status = Empty with { Waiting = [JoyConSide.Left, JoyConSide.Right] };
        couch.Press(PadButtons.None);
        Assert.Contains(Texts.JoyConLeft, screen.Waiting);
        couch.CheckReadable();

        couch.JoyCons.Status = Empty with
        {
            Players = [new(0, true, JoyConSide.Left, false), new(1, false, JoyConSide.Right, false), new(null, false, JoyConSide.Left, false), new(3, true, JoyConSide.Left, true)],
            Waiting = [JoyConSide.Left, JoyConSide.Right],
        };
        couch.Press(PadButtons.None);
        Assert.Equal([Texts.JoyConIsPair, Texts.JoyConRight, Texts.JoyConLeft, Texts.JoyConMissing], screen.Slots.Select(s => s.State));
        couch.CheckReadable();
        couch.Capture("61-joycon-quatro");

        couch.Choose(Texts.JoyConRegroup);
        Assert.Empty(couch.Expect<JoyConScreen>().Slots);
        Assert.Equal(Texts.GoBack, couch.Focused.Content);
        couch.Press(PadButtons.B);
        couch.Expect<PadsScreen>();
        Assert.False(couch.JoyCons.Searching);
    }

    [AvaloniaFact]
    public void Joy_Con_do_Switch_1_que_nao_volta_pode_ser_pareado_de_novo()
    {
        using var couch = new Couch();
        couch.JoyCons.Status = Empty with { Stale = true, Players = [new(0, true, JoyConSide.Left, false)] };
        var screen = Open(couch);
        couch.CheckReadable();
        couch.Choose(Texts.JoyConForget);
        couch.Press(PadButtons.None);
        Assert.DoesNotContain(screen.Actions, a => a.Text == Texts.JoyConForget);
    }

    [AvaloniaFact]
    public void Sem_Bluetooth_diz_o_que_fazer()
    {
        using var couch = new Couch();
        couch.JoyCons.Status = Empty with { Bluetooth = false };
        Assert.Equal([Texts.JoyConNoBluetooth], Open(couch).Steps);
        couch.CheckReadable();
    }

    [AvaloniaFact]
    public void Componente_baixado_errado_nunca_e_aberto()
    {
        var opened = 0;
        using var couch = new Couch(_ => new byte[100]);
        couch.JoyCons.Status = Empty with { Ready = false };
        couch.InstallDriver = _ =>
        {
            opened++;
            return Task.CompletedTask;
        };
        Open(couch);
        couch.CheckReadable();
        couch.Capture("62-joycon-preparar");
        couch.Choose(Texts.JoyConInstall);
        Assert.Equal(Texts.Error("HashMismatch").What, couch.Expect<ErrorScreen>().What);
        Assert.Equal(0, opened);
        couch.CheckReadable();
        couch.Choose(Texts.TryAgain);
        couch.Expect<JoyConScreen>();
        Assert.True(couch.JoyCons.Searching);
    }

    [AvaloniaTheory]
    [InlineData(DriverFailure.DriverRefused)]
    [InlineData(DriverFailure.DriverNeedsRestart)]
    public void Recusa_e_reinicio_sao_explicados(DriverFailure failure)
    {
        using var couch = new Couch();
        var shown = ErrorScreen.Explain(new DriverException(failure));
        Assert.Equal(Texts.Error(failure.ToString()), shown);
    }

    private static JoyConScreen Open(Couch couch)
    {
        couch.Shell.Go(new PadsScreen(couch.Shell, null));
        couch.Press(PadButtons.None);
        couch.Choose(Texts.JoyConTitle);
        return couch.Expect<JoyConScreen>();
    }
}
