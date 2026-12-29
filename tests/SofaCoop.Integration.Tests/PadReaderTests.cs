using SofaCoop.Platform.Input;

namespace SofaCoop.Integration.Tests;

public class PadReaderTests
{
    [Theory]
    [InlineData(@"\\?\HID#VID_054C&PID_0CE6&MI_03#8&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true, 0x0CE6, false)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&0ce6#9&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true, 0x0CE6, true)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054c_PID&09cc#9&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", true, 0x09CC, true)]
    [InlineData(@"\\?\HID#VID_045E&PID_02FF&IG_00#8&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", false, 0x02FF, false)]
    [InlineData(@"\\?\HID#VID_054C&PID_0268#8&1a2b3c&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", false, 0x0268, false)]
    [InlineData("qualquer coisa", false, 0, false)]
    public void So_controle_de_PlayStation_conhecido_e_escutado(string path, bool supported, int product, bool bluetooth)
    {
        Assert.Equal(supported, PlayStationReader.TryParsePath(path, out var foundProduct, out var foundBluetooth));
        Assert.Equal((product, bluetooth), (foundProduct, foundBluetooth));
    }

    [Fact]
    public void Endereco_vira_nome_na_arvore_de_aparelhos()
    {
        Assert.Equal(@"HID\VID_045E&PID_028E&IG_00\3&1a2b&0&0000", PlayStationReader.ToInstanceId(@"\\?\HID#VID_045E&PID_028E&IG_00#3&1a2b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"));
        Assert.Null(PlayStationReader.ToInstanceId("qualquer coisa"));
    }

    [Fact]
    public async Task Procurar_controles_neste_computador_nao_falha()
    {
        Assert.All(PlayStationReader.ListDevices(), d => Assert.StartsWith(@"\\?\", d));
        using var reader = new PadReader();
        for (var i = 0; i < 20; i++)
        {
            Assert.InRange(reader.Read().Count, 0, 4);
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }
}
