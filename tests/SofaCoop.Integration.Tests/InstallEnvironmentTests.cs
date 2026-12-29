using System.Diagnostics;
using SofaCoop.Platform.Install;

namespace SofaCoop.Integration.Tests;

public class InstallEnvironmentTests
{
    [Fact]
    public void Programa_conta_como_aberto_assim_que_abre_e_deixa_de_contar_ao_fechar()
    {
        using var box = new Sandbox();
        var name = "sofacoop-" + Guid.NewGuid().ToString("N")[..8] + ".exe";
        File.Copy(Path.Combine(System.Environment.SystemDirectory, "PING.EXE"), box.At(name));
        var environment = new InstallEnvironment();
        Assert.False(environment.IsRunning(box.At(name)));

        // O instante logo depois de abrir e de fechar é o que engana; repetir para cair nele.
        for (var i = 0; i < 40; i++)
        {
            using var process = Process.Start(new ProcessStartInfo(box.At(name), "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
            var opened = environment.IsRunning(box.At(name));
            process.Kill();
            process.WaitForExit();
            Assert.True(opened, $"tentativa {i}");
            Assert.False(environment.IsRunning(box.At(name)), $"tentativa {i}");
        }
    }

    [Fact]
    public void Programa_aberto_conta_mesmo_com_a_biblioteca_atras_de_uma_junction()
    {
        using var box = new Sandbox();
        var name = "sofacoop-" + Guid.NewGuid().ToString("N")[..8] + ".exe";
        File.Copy(Path.Combine(System.Environment.SystemDirectory, "PING.EXE"), box.At(name));
        var link = Path.Combine(box.StatePath, "biblioteca");
        InstallerTests.Junction(link, box.GamePath);
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(link, name), "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            Assert.True(new InstallEnvironment().IsRunning(Path.Combine(link, name)));
            Assert.True(new InstallEnvironment().IsRunning(box.At(name)));
        }
        finally
        {
            process.Kill();
            process.WaitForExit();
            Directory.Delete(link);
        }
    }

    [Fact]
    public void Programa_do_sistema_sem_acesso_conta_como_aberto() =>
        Assert.True(new InstallEnvironment().IsRunning(Path.Combine(System.Environment.SystemDirectory, "csrss.exe")));

    [Fact]
    public void Mesmo_nome_em_outra_pasta_nao_conta()
    {
        using var self = Process.GetCurrentProcess();
        Assert.True(new InstallEnvironment().IsRunning(System.Environment.ProcessPath!));
        Assert.False(new InstallEnvironment().IsRunning(Path.Combine(@"C:\outra", self.ProcessName + ".exe")));
    }
}
