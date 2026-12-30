using System.Text.Json;
using SofaCoop.Core;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;

namespace SofaCoop.Integration.Tests;

/// <summary>Os saves são guardados a cada partida, e o que o jogo apagou volta sozinho.</summary>
public class SaveTests
{
    private static readonly BackupPathOperation[] Returns = [new(BackupRoot.LocalLowAppData, SafeRelativePath.Parse("Estudio"), RestoreDeleted: true)];
    private static readonly BackupPathOperation[] OnlyCopies = [Returns[0] with { RestoreDeleted = false }];

    [Fact]
    public void Save_apagado_na_partida_volta_e_o_que_mudou_fica_como_esta()
    {
        using var box = new Sandbox();
        var (kept, deleted, created) = (Save(box, "save.dat"), Save(box, "campanha/dois.es3"), Save(box, "novo.dat"));
        box.Put(deleted, "campanha");
        box.Installer().BeginSession(Returns);
        File.WriteAllText(kept, "avançou");
        Directory.Delete(Path.GetDirectoryName(deleted)!, recursive: true);
        File.WriteAllText(created, "da partida");

        Assert.Equal(1, box.Installer().EndSession(Returns));
        Assert.Equal("campanha", File.ReadAllText(deleted));
        Assert.Equal("avançou", File.ReadAllText(kept));
        Assert.Equal("da partida", File.ReadAllText(created));
        Assert.False(box.Installer().HasOpenSession);

        // Fora de uma partida, apagar é escolha da pessoa.
        File.Delete(deleted);
        Assert.Equal(0, box.Installer().EndSession(Returns));
        Assert.False(File.Exists(deleted));
    }

    [Fact]
    public void Sem_a_marca_na_receita_o_save_so_e_copiado()
    {
        using var box = new Sandbox();
        box.Installer().BeginSession(OnlyCopies);
        File.Delete(Save(box, "save.dat"));
        Assert.Equal(0, box.Installer().EndSession(OnlyCopies));
        Assert.False(File.Exists(Save(box, "save.dat")));
        Assert.Equal("progresso", File.ReadAllText(Assert.Single(Copies(box))));
    }

    [Fact]
    public void Launcher_que_fechou_no_meio_devolve_na_partida_seguinte_antes_de_copiar()
    {
        using var box = new Sandbox();
        box.Installer().BeginSession(Returns);
        File.Delete(Save(box, "save.dat"));
        Assert.True(box.Installer().HasOpenSession);
        Assert.Equal(1, box.Installer().BeginSession(Returns));
        Assert.Equal(2, Copies(box).Length);
    }

    [Fact]
    public void Copias_antigas_saem_mas_a_da_instalacao_fica()
    {
        using var box = new Sandbox();
        var (plan, packages) = box.StandardMod();
        box.Installer().Install(plan, packages, null);
        for (var i = 0; i < 13; i++)
        {
            box.Installer().BeginSession(Returns);
            Thread.Sleep(2);
        }

        Assert.Equal(11, Copies(box).Length);
        Assert.Equal("progresso", File.ReadAllText(Path.Combine(box.Installer().Installed!.SaveBackups[0], "save.dat")));
    }

    [Fact]
    public void Falha_ao_devolver_nao_deixa_meio_save_e_tenta_de_novo()
    {
        for (var failAt = 1; ; failAt++)
        {
            using var box = new Sandbox();
            box.Installer().BeginSession(Returns);
            File.Delete(Save(box, "save.dat"));
            var disk = new FaultyDisk(failAt, powerLoss: true);
            var error = Record.Exception(() => box.Installer(disk).EndSession(Returns));
            if (!disk.Failed) break;
            Assert.IsType<InstallException>(error);
            Assert.True(!File.Exists(Save(box, "save.dat")) || File.ReadAllText(Save(box, "save.dat")) == "progresso");
            Assert.True(box.Installer().HasOpenSession);
            box.Installer().EndSession(Returns);
            Assert.Equal("progresso", File.ReadAllText(Save(box, "save.dat")));
        }
    }

    [Fact]
    public void Save_em_uso_impede_a_partida()
    {
        using var box = new Sandbox();
        using (new FileStream(Save(box, "save.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Throws<InstallException>(() => box.Installer().BeginSession(Returns));
        Assert.False(box.Installer().HasOpenSession);
    }

    [Theory]
    [InlineData("../../fora")]
    [InlineData("C:/Windows")]
    public void Registro_adulterado_nao_traz_arquivo_de_outra_pasta(string snapshot)
    {
        using var box = new Sandbox();
        box.Installer().BeginSession(Returns);
        var record = Directory.GetFiles(box.StatePath, "partida.json", SearchOption.AllDirectories).Single();
        File.WriteAllText(record, JsonSerializer.Serialize(new PlaySession(snapshot)));
        File.Delete(Save(box, "save.dat"));
        Assert.Equal(0, box.Installer().EndSession(Returns));
        Assert.False(box.Installer().HasOpenSession);

        File.WriteAllText(record, "{ estragado");
        box.Installer().BeginSession(Returns);
        Assert.True(box.Installer().HasOpenSession);
    }

    [Fact]
    public void Arquivo_que_reaparece_na_hora_de_devolver_nao_e_trocado()
    {
        using var box = new Sandbox();
        box.Installer().BeginSession(Returns);
        var save = Save(box, "save.dat");
        File.Delete(save);
        Assert.Equal(0, box.Installer(new RacingDisk(() => File.WriteAllText(save, "da nuvem"))).EndSession(Returns));
        Assert.Equal("da nuvem", File.ReadAllText(save));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(save)!));
    }

    [Fact]
    public void Copia_pela_metade_nao_fica_e_relogio_atrasado_nao_apaga_a_nova()
    {
        using var box = new Sandbox();
        box.Installer().BeginSession(Returns);
        var sessions = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Copies(box)[0]))))!;
        foreach (var i in Enumerable.Range(10, 12)) Directory.CreateDirectory(Path.Combine(sessions, $"2999{i}01-000000-000"));
        var before = Directory.GetDirectories(sessions).Length;
        using (new FileStream(Save(box, "save.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Throws<InstallException>(() => box.Installer().BeginSession(Returns));
        Assert.Equal(before, Directory.GetDirectories(sessions).Length);

        Thread.Sleep(2);
        box.Installer().BeginSession(Returns);
        Assert.Equal(10, Directory.GetDirectories(sessions).Length);
        File.Delete(Save(box, "save.dat"));
        Assert.Equal(1, box.Installer().EndSession(Returns));
    }

    [Fact]
    public void Atalho_de_pasta_nos_saves_e_recusado_em_vez_de_ignorado()
    {
        using var box = new Sandbox();
        var elsewhere = Directory.CreateDirectory(Path.Combine(box.UserPath, "outro")).FullName;
        var link = Path.Combine(box.UserPath, "Estudio", "saves");
        using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, elsewhere]) { CreateNoWindow = true, RedirectStandardOutput = true })!) process.WaitForExit();
        Assert.True(Directory.Exists(link));
        Assert.Equal(InstallFailure.UnsafeLink, Assert.Throws<InstallException>(() => box.Installer().BeginSession(Returns)).Failure);
        Directory.Delete(link);
    }

    /// <summary>Alguém recria o save entre a cópia e a troca.</summary>
    private sealed class RacingDisk(Action before) : IDisk
    {
        private readonly WindowsDisk _real = new();

        public void CreateDirectory(string path) => _real.CreateDirectory(path);

        public void Write(string path, Stream content) => _real.Write(path, content);

        public void Copy(string source, string destination) => _real.Copy(source, destination);

        public void MoveReplace(string source, string destination) => _real.MoveReplace(source, destination);

        public void MoveNew(string source, string destination)
        {
            before();
            _real.MoveNew(source, destination);
        }

        public void DeleteFile(string path) => _real.DeleteFile(path);

        public void DeleteEmptyDirectory(string path) => _real.DeleteEmptyDirectory(path);
    }

    private static string Save(Sandbox box, string name) => Path.GetFullPath(Path.Combine(box.UserPath, "Estudio", name));

    private static string[] Copies(Sandbox box) => Directory.GetFiles(box.StatePath, "save.dat", SearchOption.AllDirectories);
}
