using SofaCoop.Platform.Diagnostics;
using SofaCoop.Platform.Input;

namespace SofaCoop.Integration.Tests;

public sealed class DiagnosticsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sofacoop-testes-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(@"C:\Users\maria\AppData\x", @"%USERPROFILE%\AppData\x")]
    [InlineData("c:/users/MARIA/x", "%USERPROFILE%/x")]
    [InlineData(@"""C:\\Users\\maria\\x""", @"""%USERPROFILE%\\x""")]
    [InlineData(@"D:\Users\joao\x", @"D:\Users\<usuário>\x")]
    [InlineData("olá maria, em PC-SALA", "olá <usuário>, em <computador>")]
    [InlineData("mariana fica", "mariana fica")]
    [InlineData("id 76561198000000001", "id <steamid>")]
    [InlineData("a.b+c@exemplo.com", "<e-mail>")]
    [InlineData("apikey: abc123", "apikey: <removido>")]
    [InlineData("Authorization: Bearer abcdefghijklmnopqrstuvwxyz", "Authorization: <removido>")]
    public void Diagnostico_nao_leva_dado_pessoal(string text, string expected) =>
        Assert.Equal(expected, new Redactor("maria", "PC-SALA", @"C:\Users\maria").Clean(text));

    [Fact]
    public void Registro_gira_e_guarda_so_os_ultimos()
    {
        var log = new FileLog(_folder, maxBytes: 200);
        for (var i = 0; i < 50; i++) log.Write($"linha {i} com algum texto para encher");
        Assert.Equal(3, Directory.GetFiles(_folder).Length);
        Assert.Contains("linha 49", File.ReadAllText(log.FilePath), StringComparison.Ordinal);
        Assert.All(Directory.GetFiles(_folder), f => Assert.True(new FileInfo(f).Length < 400));
    }

    [Fact]
    public void XInput_responde_sem_controle_conectado() => Assert.InRange(new XInputReader().Read().Count, 0, 4);
}
