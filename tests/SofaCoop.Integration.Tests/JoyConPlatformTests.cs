using SofaCoop.Core;
using SofaCoop.Core.JoyCons;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.JoyCons;

namespace SofaCoop.Integration.Tests;

public class JoyConPlatformTests
{
    [Theory]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002057e_PID&2006#8&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true, JoyConSide.Left)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002057e_PID&2007#8&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true, JoyConSide.Right)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002057e_PID&2009#8&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", false, JoyConSide.Right)]
    [InlineData("qualquer coisa", false, JoyConSide.Left)]
    public void So_Joy_Con_1_e_escutado(string path, bool expected, JoyConSide side)
    {
        Assert.Equal(expected, JoyCon1Source.TryIdentify(path, out var found));
        if (expected) Assert.Equal(side, found);
    }

    [Fact]
    public void Estado_vira_o_relatorio_que_o_componente_espera()
    {
        var report = VirtualPads.Report(7, new GamepadState(PadButtons.A | PadButtons.Guide, true, false, 1, -1, 0, 0.5));
        Assert.Equal([20u, 7u, 0x00FF1400u, 0x80017FFFu, 0x40000000u], report);
    }

    [Fact]
    public async Task Procurar_neste_computador_nao_falha_nem_trava()
    {
        var log = new List<string>();
        void Write(string line)
        {
            lock (log) log.Add(line);
        }

        // Liga a procura de verdade por um instante. Só escuta: sem Joy-Con conhecido nem SYNC, não conecta em nada.
        using var two = new JoyCon2Source(Write);
        using var one = new JoyCon1Source(Write);
        two.Search(false, ["2:000000000000"]);
        one.Search(false, ["1:nenhum"]);
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        two.Search(false, []);
        one.Search(false, []);
        lock (log) TestContext.Current.TestOutputHelper!.WriteLine($"Bluetooth {two.Available}; {string.Join(" | ", log)}");
    }

    [Fact]
    public async Task Instalador_trocado_nao_abre()
    {
        var file = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(file, "outra coisa", TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<HashMismatchException>(() => PadDriver.InstallAsync(file, _ => throw new InvalidOperationException("abriu")));
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>Com o componente instalado: cria um controle, aperta A e confere pelo mesmo leitor da tela.</summary>
    [Fact]
    public async Task Controle_criado_aparece_para_os_jogos()
    {
        var pads = new VirtualPads();
        if (!pads.Installed)
        {
            Assert.Throws<IOException>(pads.Plug);
            Assert.Equal(0, pads.Plugged);
            Assert.Skip("ViGEmBus não está instalado");
        }

        using var pad = pads.Plug();
        using var reader = new SofaCoop.Platform.Input.PadReader(() => pads.Plugged);
        PadState? seen = null;
        for (var i = 0; i < 100 && seen is null; i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            if (pad.Send(new GamepadState(PadButtons.LeftThumb, false, false, 0.5, 0, 0, 0)) && pad.Slot is { } slot) seen = reader.Read().FirstOrDefault(p => p.Slot == slot && p.Buttons == PadButtons.LeftThumb);
        }

        Assert.NotNull(seen);
        Assert.InRange(seen.StickX, 0.49, 0.51);
    }
}
