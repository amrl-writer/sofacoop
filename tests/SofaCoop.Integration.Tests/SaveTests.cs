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
        Assert.Single(Copies(box));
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
            File.WriteAllText(Save(box, "save.dat"), $"partida {i}");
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

    [Theory]
    [InlineData(0)]
    [InlineData(200_000)]
    public void Save_vazio_ou_zerado_volta_sozinho_mesmo_sem_a_marca(int zeros)
    {
        using var box = new Sandbox();
        var (save, changed, wasEmpty) = (Save(box, "save.dat"), Save(box, "outro.dat"), Save(box, "vazio.dat"));
        File.WriteAllText(changed, "antes");
        File.WriteAllText(wasEmpty, "");
        box.Installer().BeginSession(OnlyCopies);
        File.WriteAllBytes(save, new byte[zeros]);
        File.WriteAllText(changed, "depois");
        Assert.Equal(1, box.Installer().EndSession(OnlyCopies));
        Assert.Equal("progresso", File.ReadAllText(save));
        Assert.Equal("depois", File.ReadAllText(changed));
        Assert.Equal("", File.ReadAllText(wasEmpty));
    }

    [Fact]
    public void Registro_do_jogo_nao_e_save()
    {
        using var box = new Sandbox();
        File.WriteAllText(Save(box, "Player.log"), "muito texto");
        box.Installer().BeginSession(Returns);
        File.WriteAllText(Save(box, "Player.log"), "");
        Assert.Equal(0, box.Installer().EndSession(Returns));
        Assert.Empty(Directory.GetFiles(box.StatePath, "*.log", SearchOption.AllDirectories));
    }

    [Fact]
    public void Voltar_a_uma_copia_guarda_o_save_de_agora_e_da_para_desfazer()
    {
        using var box = new Sandbox();
        var (save, extra) = (Save(box, "save.dat"), Save(box, "novo.dat"));
        Play(box, () => File.WriteAllText(save, "estragado, mas com conteúdo"));
        File.WriteAllText(extra, "criado depois");

        var good = Assert.Single(box.Installer().ListSaves(OnlyCopies));
        Assert.False(good.FromInstall);
        box.Installer().RestoreSave(OnlyCopies, good.Id);
        Assert.Equal("progresso", File.ReadAllText(save));
        Assert.Equal("criado depois", File.ReadAllText(extra));

        box.Installer().RestoreSave(OnlyCopies, box.Installer().ListSaves(OnlyCopies)[0].Id);
        Assert.Equal("estragado, mas com conteúdo", File.ReadAllText(save));
    }

    [Fact]
    public void Lista_so_mostra_saves_diferentes_e_a_copia_mais_velha_sobrevive_a_troca()
    {
        using var box = new Sandbox();
        for (var i = 0; i < 3; i++) Play(box, () => { });
        Assert.Empty(box.Installer().ListSaves(OnlyCopies));
        for (var i = 0; i < 12; i++) Play(box, () => File.WriteAllText(Save(box, "save.dat"), $"partida {i}"));
        var copies = box.Installer().ListSaves(OnlyCopies);
        Assert.Equal(10, copies.Count);
        Assert.Equal(copies.OrderByDescending(c => c.When), copies);
        box.Installer().RestoreSave(OnlyCopies, copies[^1].Id);
        Assert.Equal("partida 1", File.ReadAllText(Save(box, "save.dat")));

        // Testar uma por uma não apaga as que faltam, e a que está em uso sai da lista.
        foreach (var copy in copies) box.Installer().RestoreSave(OnlyCopies, copy.Id);
        Assert.Equal(10, box.Installer().ListSaves(OnlyCopies).Count);
    }

    [Fact]
    public void Troca_interrompida_guarda_o_que_foi_jogado_por_fora_antes_de_terminar()
    {
        using var box = new Sandbox();
        var save = Save(box, "save.dat");
        Play(box, () => File.WriteAllText(save, "novo"));
        var id = box.Installer().ListSaves(OnlyCopies)[0].Id;
        using (new FileStream(save, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Equal(InstallFailure.SaveSwapPending, Assert.Throws<InstallException>(() => box.Installer().RestoreSave(OnlyCopies, id)).Failure);
        File.WriteAllText(save, "jogado pela Steam");
        box.Installer().EndSession(OnlyCopies);
        Assert.Equal("progresso", File.ReadAllText(save));
        Assert.Contains("jogado pela Steam", Copies(box).Select(File.ReadAllText));
    }

    [Fact]
    public void Testar_as_copias_jogando_entre_uma_e_outra_nao_apaga_as_que_faltam()
    {
        using var box = new Sandbox();
        for (var i = 0; i < 12; i++) Play(box, () => File.WriteAllText(Save(box, "save.dat"), $"partida {i}"));
        var expected = Enumerable.Range(1, 10).Select(i => $"partida {i}").ToHashSet();
        for (var i = 10; i >= 1; i--)
        {
            Assert.Superset(expected, Copies(box).Select(File.ReadAllText).ToHashSet());
            var wanted = box.Installer().ListSaves(OnlyCopies).Single(c => File.ReadAllText(Directory.GetFiles(Directory.GetDirectories(box.StatePath, c.Id, SearchOption.AllDirectories).Single(), "save.dat", SearchOption.AllDirectories).Single()) == $"partida {i}");
            box.Installer().RestoreSave(OnlyCopies, wanted.Id);
            Assert.Equal($"partida {i}", File.ReadAllText(Save(box, "save.dat")));
            Play(box, () => File.WriteAllText(Save(box, "save.dat"), $"teste {i}"));
        }
    }

    [Fact]
    public void Troca_que_nao_consegue_terminar_nao_acumula_copias_e_aceita_outra_escolha()
    {
        using var box = new Sandbox();
        var save = Save(box, "save.dat");
        Play(box, () => File.WriteAllText(save, "meio"));
        Play(box, () => File.WriteAllText(save, "novo"));
        var copies = box.Installer().ListSaves(OnlyCopies);
        using (new FileStream(save, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            for (var i = 0; i < 5; i++) Assert.Throws<InstallException>(() => box.Installer().RestoreSave(OnlyCopies, copies[1].Id));
            for (var i = 0; i < 5; i++) Assert.Throws<InstallException>(() => box.Installer().BeginSession(OnlyCopies));
        }

        Assert.Equal(3, Copies(box).Length);
        box.Installer().RestoreSave(OnlyCopies, copies[0].Id);
        Assert.Equal("meio", File.ReadAllText(save));
        Assert.False(box.Installer().HasOpenSession);
    }

    [Fact]
    public void Queda_ao_copiar_nao_deixa_metade_na_lista()
    {
        for (var failAt = 1; ; failAt++)
        {
            using var box = new Sandbox();
            File.WriteAllText(Save(box, "mundo.fwl"), "par");
            var disk = new FaultyDisk(failAt, powerLoss: true);
            Record.Exception(() => box.Installer(disk).BeginSession(OnlyCopies));
            File.WriteAllText(Save(box, "save.dat"), "novo");
            foreach (var copy in box.Installer().ListSaves(OnlyCopies))
            {
                box.Installer().RestoreSave(OnlyCopies, copy.Id);
                Assert.Equal(("progresso", "par"), (File.ReadAllText(Save(box, "save.dat")), File.ReadAllText(Save(box, "mundo.fwl"))));
            }

            if (!disk.Failed) break;
        }
    }

    [Fact]
    public void Trocar_o_save_com_o_jogo_ainda_abrindo_mantem_a_protecao()
    {
        using var box = new Sandbox();
        var save = Save(box, "save.dat");
        Play(box, () => File.WriteAllText(save, "novo"));
        box.Installer().BeginSession(Returns);
        box.Installer().RestoreSave(Returns, box.Installer().ListSaves(Returns)[0].Id);
        File.Delete(save);
        Assert.Equal(1, box.Installer().EndSession(Returns));
        Assert.Equal("progresso", File.ReadAllText(save));
    }

    [Fact]
    public void Queda_em_qualquer_ponto_da_troca_termina_com_um_save_inteiro()
    {
        for (var failAt = 1; ; failAt++)
        {
            using var box = new Sandbox();
            var second = Save(box, "mundo.fwl");
            File.WriteAllText(second, "par antigo");
            Play(box, () =>
            {
                File.WriteAllText(Save(box, "save.dat"), "novo");
                File.WriteAllText(second, "par novo");
            });
            var id = Assert.Single(box.Installer().ListSaves(OnlyCopies)).Id;
            var disk = new FaultyDisk(failAt, powerLoss: true);
            var error = Record.Exception(() => box.Installer(disk).RestoreSave(OnlyCopies, id));
            if (!disk.Failed) break;
            Assert.IsType<InstallException>(error);
            box.Installer().EndSession(OnlyCopies);
            Assert.Contains((File.ReadAllText(Save(box, "save.dat")), File.ReadAllText(second)), new[] { ("novo", "par novo"), ("progresso", "par antigo") });
            Assert.False(box.Installer().HasOpenSession);
        }
    }

    [Fact]
    public void Troca_exige_jogo_fechado_e_copia_que_existe()
    {
        using var box = new Sandbox();
        Play(box, () => File.WriteAllText(Save(box, "save.dat"), "novo"));
        var id = box.Installer().ListSaves(OnlyCopies)[0].Id;
        foreach (var other in new[] { "../../fora", "C:/Windows", "20200101-000000-000" })
            Assert.Equal(InstallFailure.SaveCopyMissing, Assert.Throws<InstallException>(() => box.Installer().RestoreSave(OnlyCopies, other)).Failure);
        box.Environment.Running = true;
        Assert.Equal(InstallFailure.GameRunning, Assert.Throws<InstallException>(() => box.Installer().RestoreSave(OnlyCopies, id)).Failure);
        Assert.Equal("novo", File.ReadAllText(Save(box, "save.dat")));
    }

    /// <summary>Com uma cópia dos arquivos de um jogo de verdade. Os originais só são lidos.</summary>
    [Fact]
    public void Arquivos_de_um_jogo_de_verdade_voltam_iguais()
    {
        var real = Environment.GetEnvironmentVariable("SOFACOOP_SAVES_REAIS") ?? "";
        Assert.SkipUnless(Directory.Exists(real), "Defina SOFACOOP_SAVES_REAIS com a pasta de saves de um jogo.");
        using var box = new Sandbox();
        var files = Directory.GetFiles(real, "*.es3", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        var copies = files.Select(f => (Hash: FileHash.Compute(f), Path: Save(box, Path.GetRelativePath(real, f)))).ToList();
        foreach (var (file, copy) in files.Zip(copies))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(copy.Path)!);
            File.Copy(file, copy.Path);
        }

        box.Installer().BeginSession(Returns);
        File.Delete(copies[0].Path);
        foreach (var copy in copies.Skip(1)) File.WriteAllBytes(copy.Path, new byte[500]);
        Assert.Equal(copies.Count, box.Installer().EndSession(Returns));
        Assert.All(copies, c => Assert.Equal(c.Hash, FileHash.Compute(c.Path)));

        foreach (var copy in copies) File.WriteAllText(copy.Path, "estragado");
        box.Installer().RestoreSave(Returns, box.Installer().ListSaves(Returns)[^1].Id);
        Assert.All(copies, c => Assert.Equal(c.Hash, FileHash.Compute(c.Path)));
    }

    private static void Play(Sandbox box, Action game)
    {
        box.Installer().BeginSession(OnlyCopies);
        game();
        box.Installer().EndSession(OnlyCopies);
        Thread.Sleep(2);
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
        foreach (var i in Enumerable.Range(10, 12)) Directory.CreateDirectory(Path.Combine(sessions, $"299901{i}-000000-000"));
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

        public void MoveDirectory(string source, string destination) => _real.MoveDirectory(source, destination);

        public void DeleteFile(string path) => _real.DeleteFile(path);

        public void DeleteEmptyDirectory(string path) => _real.DeleteEmptyDirectory(path);
    }

    private static string Save(Sandbox box, string name) => Path.GetFullPath(Path.Combine(box.UserPath, "Estudio", name));

    private static string[] Copies(Sandbox box) => Directory.GetFiles(box.StatePath, "save.dat", SearchOption.AllDirectories);
}
