using System.Diagnostics;
using SofaCoop.Core;
using SofaCoop.Core.Install;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;

namespace SofaCoop.Integration.Tests;

public class InstallerTests
{
    [Fact]
    public void Instalar_e_voltar_deixa_a_pasta_identica()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        box.Installer().Install(plan, packages, "123");

        Assert.Equal("do mod", File.ReadAllText(box.At("winhttp.dll")));
        Assert.Equal("bbb", File.ReadAllText(box.At("BepInEx/plugins/mod/b.dll")));
        Assert.Contains("Jogadores = 2", File.ReadAllText(box.At("dados/config.ini")), StringComparison.Ordinal);
        Assert.Contains("Largura = 1920", File.ReadAllText(box.At("dados/config.ini")), StringComparison.Ordinal);
        Assert.False(File.Exists(box.At("LEIAME.md")));
        var record = box.Installer().Installed!;
        Assert.Equal("123", record.GameBuild);
        Assert.Equal("progresso", File.ReadAllText(Path.Combine(Assert.Single(record.SaveBackups), "save.dat")));
        Assert.Empty(box.Installer().FindChanges());

        var report = box.Installer().Uninstall(RestoreMode.KeepChanged);
        Assert.Empty(report.Kept);
        Assert.Equal(before, box.Snapshot());
        Assert.Null(box.Installer().Installed);
        Assert.True(Directory.Exists(record.SaveBackups[0]), "o backup dos saves continua guardado");
    }

    [Fact]
    public void Queda_de_energia_em_cada_passo_da_instalacao_e_recuperada()
    {
        var steps = 0;
        var confirmed = 0;
        for (var step = 1; ; step++)
        {
            using var box = new Sandbox();
            var before = box.Snapshot();
            var (plan, packages) = box.StandardMod();
            var disk = new FaultyDisk(step, powerLoss: true);
            try { box.Installer(disk).Install(plan, packages, null); }
            catch (InstallException) { }
            if (!disk.Failed) break;
            steps++;

            var result = box.Installer().Recover();
            Assert.False(box.Installer().NeedsRecovery);
            if (box.Installer().Installed is not null)
            {
                Assert.Contains(result, new[] { RecoveryResult.InstallConfirmed, RecoveryResult.NothingToDo });
                confirmed++;
                Assert.Empty(box.Installer().FindChanges());
                box.Installer().Uninstall(RestoreMode.KeepChanged);
            }

            Assert.True(before == box.Snapshot(), $"passo {step} ({result}):\n{before}\n{box.Snapshot()}");
        }

        Assert.True(steps > 30, $"só {steps} passos");
        Assert.True(confirmed > 0);
    }

    [Fact]
    public void Erro_comum_em_cada_passo_desfaz_na_hora()
    {
        for (var step = 1; ; step++)
        {
            using var box = new Sandbox();
            var before = box.Snapshot();
            var (plan, packages) = box.StandardMod();
            var disk = new FaultyDisk(step, powerLoss: false);
            Exception? error = null;
            try { box.Installer(disk).Install(plan, packages, null); }
            catch (InstallException ex) { error = ex; }
            if (!disk.Failed) break;

            if (error is null) box.Installer().Uninstall(RestoreMode.KeepChanged, recoverFirst: true);
            else Assert.False(box.Installer().NeedsRecovery);
            Assert.True(before == box.Snapshot(), $"passo {step}");
        }
    }

    [Theory]
    [InlineData(RestoreMode.KeepChanged)]
    [InlineData(RestoreMode.SetAsideChanged)]
    public void Queda_em_cada_passo_da_volta_e_da_recuperacao_termina_certo(RestoreMode mode)
    {
        for (var step = 1; ; step++)
        {
            using var box = new Sandbox();
            var before = box.Snapshot();
            var (plan, packages) = box.StandardMod();
            box.Installer().Install(plan, packages, null);
            if (mode == RestoreMode.SetAsideChanged) box.Put("BepInEx/LogOutput.log", "log");

            var disk = new FaultyDisk(step, powerLoss: true);
            try { box.Installer(disk).Uninstall(mode); }
            catch (InstallException) { }
            if (!disk.Failed) break;

            // Cai de novo durante a própria recuperação, e só depois consegue terminar.
            try { box.Installer(new FaultyDisk(3, powerLoss: true)).Recover(); }
            catch (InstallException) { }
            box.Installer().Recover();
            if (box.Installer().Installed is not null) box.Installer().Uninstall(mode);
            Assert.True(before == box.Snapshot(), $"passo {step}");
        }
    }

    [Fact]
    public void Arquivo_alterado_pela_pessoa_fica_e_o_original_e_guardado()
    {
        using var box = new Sandbox();
        var (plan, packages) = box.StandardMod();
        box.Installer().Install(plan, packages, null);
        box.Put("dados/config.ini", "minha versão");
        box.Put("BepInEx/config/mod.cfg", "criado pelo mod");
        Assert.Equal(["dados/config.ini", "BepInEx/config/mod.cfg"], box.Installer().FindChanges());

        var report = box.Installer().Uninstall(RestoreMode.KeepChanged);
        Assert.Equal(["dados/config.ini", "BepInEx/config/mod.cfg"], report.Kept);
        Assert.Equal("minha versão", File.ReadAllText(box.At("dados/config.ini")));
        Assert.Contains("Largura", File.ReadAllText(Path.Combine(report.SetAsideFolder, "originais", "dados/config.ini")), StringComparison.Ordinal);
        Assert.False(File.Exists(box.At("BepInEx/core/a.dll")));
    }

    [Fact]
    public void Guardar_alterados_devolve_a_pasta_identica_sem_perder_nada()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        box.Installer().Install(plan, packages, null);
        box.Put("dados/config.ini", "minha versão");
        box.Put("BepInEx/cache/x.dat", "cache");
        Directory.CreateDirectory(box.At("BepInEx/patchers/vazia"));

        var report = box.Installer().Uninstall(RestoreMode.SetAsideChanged);
        Assert.Equal(before, box.Snapshot());
        Assert.Equal("minha versão", File.ReadAllText(Path.Combine(report.SetAsideFolder, "dados/config.ini")));
        Assert.Equal("cache", File.ReadAllText(Path.Combine(report.SetAsideFolder, "BepInEx/cache/x.dat")));
    }

    [Fact]
    public void Arquivo_do_mod_apagado_pela_pessoa_nao_atrapalha_a_volta()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        box.Installer().Install(plan, packages, null);
        File.Delete(box.At("winhttp.dll"));
        Directory.Delete(box.At("BepInEx"), recursive: true);
        box.Installer().Uninstall(RestoreMode.KeepChanged);
        Assert.Equal(before, box.Snapshot());
    }

    [Fact]
    public void Condicoes_ruins_impedem_antes_de_mexer_na_pasta()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        InstallFailure Try() => Assert.Throws<InstallException>(() => box.Installer().Install(plan, packages, null)).Failure;

        box.Environment.Running = true;
        Assert.Equal(InstallFailure.GameRunning, Try());
        box.Environment.Running = false;
        box.Environment.Free = 1000;
        Assert.Equal(InstallFailure.NotEnoughSpace, Try());
        box.Environment.Free = long.MaxValue;
        Assert.Equal(before, box.Snapshot());
        Assert.Equal(InstallFailure.NotInstalled, Assert.Throws<InstallException>(() => box.Installer().Uninstall(RestoreMode.KeepChanged)).Failure);

        box.Installer().Install(plan, packages, null);
        Assert.Equal(InstallFailure.AlreadyInstalled, Try());
        box.Environment.Running = true;
        Assert.Equal(InstallFailure.GameRunning, Assert.Throws<InstallException>(() => box.Installer().Uninstall(RestoreMode.KeepChanged)).Failure);
    }

    [Fact]
    public void Jogo_que_esta_terminando_de_fechar_nao_impede_voltar_ao_original()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        box.Environment.ClosesAfter = 3;
        box.Installer().Install(plan, packages, null);
        box.Environment.ClosesAfter = 3;
        box.Installer().Uninstall(RestoreMode.KeepChanged);
        Assert.Equal(before, box.Snapshot());
    }

    [Fact]
    public void Saves_da_nuvem_sao_guardados_por_conta()
    {
        using var box = new Sandbox();
        var accounts = new[] { "111", "222" }.Select(a => Path.Combine(box.UserPath, "userdata", a)).ToList();
        foreach (var account in accounts) box.Put(Path.Combine(account, "999", "remote", "mundo.db"), "mundo de " + Path.GetFileName(account));
        var neverPlayed = Directory.CreateDirectory(Path.Combine(box.UserPath, "userdata", "333")).FullName;
        box.Environment.CloudFolders = [.. accounts, neverPlayed];
        var (plan, packages) = box.Plan(box.OpenZip(box.Zip(("a.dll", "a"))), """
            {"op":"extract","from":".","to":"."},
            {"op":"backupPath","root":"steamCloud","path":"999/remote"}
            """);
        box.Installer().Install(plan, packages, null);
        var saved = Directory.GetFiles(box.StatePath, "mundo.db", SearchOption.AllDirectories).Select(File.ReadAllText).Order();
        Assert.Equal(["mundo de 111", "mundo de 222"], saved);
    }

    [Fact]
    public void Save_da_nuvem_em_uso_impede_a_instalacao_com_aviso_proprio()
    {
        using var box = new Sandbox();
        var account = Path.Combine(box.UserPath, "userdata", "111");
        var save = Path.Combine(account, "999", "remote", "mundo.db");
        box.Put(save, "mundo");
        box.Environment.CloudFolders = [account];
        var before = box.Snapshot();
        var (plan, packages) = box.Plan(box.OpenZip(box.Zip(("a.dll", "a"))), """
            {"op":"extract","from":".","to":"."},
            {"op":"backupPath","root":"steamCloud","path":"999/remote"}
            """);
        using (new FileStream(save, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Equal(InstallFailure.CloudSaveBusy, Assert.Throws<InstallException>(() => box.Installer().Install(plan, packages, null)).Failure);
        Assert.Equal(before, box.Snapshot());
        box.Installer().Install(plan, packages, null);
    }

    [Fact]
    public void Arquivo_em_uso_desfaz_a_instalacao()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        using (new FileStream(box.At("dados/config.ini"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.Throws<InstallException>(() => box.Installer().Install(plan, packages, null));
        Assert.False(box.Installer().NeedsRecovery);
        Assert.Equal(before, box.Snapshot());
    }

    [Fact]
    public void Antivirus_apagando_a_dll_e_detectado_e_desfeito()
    {
        using var box = new Sandbox();
        var before = box.Snapshot();
        var (plan, packages) = box.StandardMod();
        var error = Assert.Throws<InstallException>(() => box.Installer(new AntivirusDisk()).Install(plan, packages, null));
        Assert.Equal(InstallFailure.FileBlocked, error.Failure);
        Assert.Equal(before, box.Snapshot());
    }

    [Fact]
    public void Junction_no_caminho_e_recusada()
    {
        using var box = new Sandbox();
        var outside = Directory.CreateDirectory(Path.Combine(box.UserPath, "fora")).FullName;
        var (plan, packages) = box.StandardMod();
        Junction(box.At("BepInEx"), outside);
        var error = Assert.Throws<InstallException>(() => box.Installer().Install(plan, packages, null));
        Assert.Equal(InstallFailure.UnsafeLink, error.Failure);
        Assert.Empty(Directory.GetFileSystemEntries(outside));
        Directory.Delete(box.At("BepInEx"));
    }

    [Fact]
    public void Volta_nao_segue_junction_criada_dentro_da_pasta_do_mod()
    {
        using var box = new Sandbox();
        var outside = Directory.CreateDirectory(Path.Combine(box.UserPath, "fora")).FullName;
        File.WriteAllText(Path.Combine(outside, "importante.txt"), "não apagar");
        var (plan, packages) = box.StandardMod();
        box.Installer().Install(plan, packages, null);
        Junction(box.At("BepInEx/link"), outside);
        box.Installer().Uninstall(RestoreMode.SetAsideChanged);
        Assert.Equal("não apagar", File.ReadAllText(Path.Combine(outside, "importante.txt")));
        Directory.Delete(box.At("BepInEx/link"));
    }

    [Fact]
    public void Registro_adulterado_nao_sai_da_pasta_do_jogo()
    {
        using var box = new Sandbox();
        var victim = Path.Combine(box.UserPath, "vitima.txt");
        File.WriteAllText(victim, "x");
        var store = new StateStore(box.StatePath, box.GamePath, new WindowsDisk());
        Directory.CreateDirectory(store.Folder);
        store.WriteInstalled(new InstallRecord(1, "x", box.GamePath, null, DateTimeOffset.UnixEpoch,
            [new FileRecord("../usuario/vitima.txt", FileHash.Compute(victim), null, null)], [], []));
        Assert.Throws<UnsafePathException>(() => box.Installer().Uninstall(RestoreMode.KeepChanged));
        Assert.True(File.Exists(victim));
    }

    [Fact]
    public void Duas_janelas_no_mesmo_jogo_nao_instalam_juntas()
    {
        using var box = new Sandbox();
        var (plan, packages) = box.StandardMod();
        using var _ = new StateStore(box.StatePath, box.GamePath, new WindowsDisk()).Lock();
        Assert.Equal(InstallFailure.Busy, Assert.Throws<InstallException>(() => box.Installer().Install(plan, packages, null)).Failure);
    }

    [Fact]
    public void Raiz_do_disco_nao_e_pasta_de_jogo() =>
        Assert.Throws<UnsafePathException>(() => new GameFolder(Path.GetPathRoot(Path.GetTempPath())!));

    internal static void Junction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", Path.GetFullPath(link), target]) { CreateNoWindow = true, RedirectStandardOutput = true })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private sealed class AntivirusDisk : IDisk
    {
        private readonly WindowsDisk _real = new();

        public void CreateDirectory(string path) => _real.CreateDirectory(path);
        public void Write(string path, Stream content) => _real.Write(path, content);
        public void Copy(string source, string destination) => _real.Copy(source, destination);
        public void MoveDirectory(string source, string destination) => _real.MoveDirectory(source, destination);
        public void DeleteFile(string path) => _real.DeleteFile(path);
        public void DeleteEmptyDirectory(string path) => _real.DeleteEmptyDirectory(path);

        public void MoveReplace(string source, string destination)
        {
            _real.MoveReplace(source, destination);
            if (destination.EndsWith("a.dll", StringComparison.Ordinal)) File.Delete(destination);
        }

        public void MoveNew(string source, string destination)
        {
            throw new NotImplementedException();
        }
    }
}

internal static class InstallerTestExtensions
{
    public static void Uninstall(this Installer installer, RestoreMode mode, bool recoverFirst)
    {
        if (recoverFirst) installer.Recover();
        installer.Uninstall(mode);
    }
}
