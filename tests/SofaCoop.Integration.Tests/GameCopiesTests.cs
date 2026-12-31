using System.Text;
using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Integration.Tests;

/// <summary>Uma pasta de jogo por pessoa (ADR 0019). O que mais importa: o jogo da Steam nunca muda.</summary>
public sealed class GameCopiesTests : IDisposable
{
    private readonly Sandbox _box = new();
    private readonly Recipe _recipe;
    private readonly Dictionary<string, IPackageContents> _packages;
    private readonly string _before;

    public GameCopiesTests()
    {
        // Grande o bastante para virar link, e uma das DLLs que o mod troca.
        File.WriteAllText(_box.At("dados/grande.pak"), new string('g', 2_000_000));
        File.WriteAllText(_box.At("steam_api64.dll"), new string('s', 2_000_000));
        var package = _box.OpenZip(_box.Zip(("steam_api64.dll", "do mod"), ("mod.ini", "[a]\nnome = velho\nfica = sim\n"), ("abre.exe", "iniciador")));
        (var recipe, _packages) = _box.Mod(package, """{"op":"extract","from":".","to":"."}""");
        _recipe = recipe with
        {
            Players = recipe.Players with { Max = 2 },
            Launch = new LaunchInfo(LaunchKind.MultiInstance)
            {
                Copies = new CopySetup
                {
                    Launcher = SafeRelativePath.Parse("abre.exe"),
                    Ini = [new(SafeRelativePath.Parse("mod.ini"), "a", "nome", "Jogador {player}"), new(SafeRelativePath.Parse("mod.ini"), "a", "senha", "{room}")],
                    Files = [new(BackupRoot.RoamingAppData, SafeRelativePath.Parse("Jogo/g.xml"), ["<n>{players}</n>"], Utf16: true)],
                },
            },
        };
        _before = _box.Snapshot();
    }

    private string Users => Path.Combine(_box.StatePath, "jogadores");

    private GameCopies Copies => new(_recipe, new InstalledGame(999, _box.GamePath, "1", true), Users, _box.Environment);

    [Fact]
    public void Monta_abre_e_tira_sem_mudar_o_jogo()
    {
        var copies = Copies;
        Assert.Null(copies.Installed);
        copies.Build(_packages);
        Assert.True(copies.IsCurrent);
        Assert.Equal(3, copies.Installed!.Files.Count);
        Assert.Equal(_before, _box.Snapshot());

        foreach (var player in new[] { 1, 2 })
        {
            string At(string path) => Path.Combine(copies.FolderOf(player), path);
            Assert.Equal("do mod", File.ReadAllText(At("steam_api64.dll")));
            Assert.Equal("executavel", File.ReadAllText(At("Jogo.exe")));
            var start = copies.Prepare(new InstanceContext(player, 2, "kbm", default, "sala", null));
            Assert.Equal(At("abre.exe"), start.FileName);
            Assert.Equal(copies.UserOf(player), start.Environment["USERPROFILE"]);
            var ini = File.ReadAllText(At("mod.ini"));
            Assert.Contains($"nome = Jogador {player}", ini, StringComparison.Ordinal);
            Assert.Contains("senha = sala", ini, StringComparison.Ordinal);
            Assert.Contains("fica = sim", ini, StringComparison.Ordinal);
            var xml = File.ReadAllBytes(Path.Combine(start.Environment["APPDATA"]!, "Jogo", "g.xml"));
            Assert.Equal([0xFF, 0xFE], xml[..2]);
            Assert.Equal("<n>2</n>\r\n", Encoding.Unicode.GetString(xml[2..]));
        }

        // Configurar não faz parecer que o mod mudou.
        Assert.True(copies.IsCurrent);
        Assert.Equal(_before, _box.Snapshot());
        copies.Remove();
        Assert.Null(copies.Installed);
        Assert.False(Directory.Exists(Path.GetDirectoryName(copies.Root)));
        Assert.True(File.Exists(Path.Combine(copies.UserOf(1), "AppData", "Roaming", "Jogo", "g.xml")));
        Assert.Equal(_before, _box.Snapshot());
    }

    /// <summary>O jogo abre em outra pasta: um caminho relativo o faria ignorar a configuração e brigar pela tela cheia.</summary>
    [Fact]
    public void Pasta_de_dados_relativa_chega_inteira_ao_jogo()
    {
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, Users);
        Assert.SkipWhen(Path.IsPathRooted(relative), "pasta temporária em outro disco");
        var copies = new GameCopies(_recipe, new InstalledGame(999, _box.GamePath, "1", true), relative, _box.Environment);
        copies.Build(_packages);
        var start = copies.Prepare(new InstanceContext(1, 2, "kbm", default, "sala", null));
        Assert.Equal(Copies.UserOf(1), start.Environment["USERPROFILE"]);
        Assert.StartsWith(Users, start.Environment["APPDATA"], StringComparison.Ordinal);
    }

    [Fact]
    public void Jogo_atualizado_ou_mod_mexido_pede_para_montar_de_novo()
    {
        var copies = Copies;
        copies.Build(_packages);
        var changed = _recipe with { Packages = [_recipe.Packages[0] with { Sha256 = new string('b', 64) }] };
        Assert.False(new GameCopies(changed, new InstalledGame(999, _box.GamePath, "1", true), Users, _box.Environment).IsCurrent);

        File.WriteAllText(Path.Combine(copies.FolderOf(2), "steam_api64.dll"), "outra");
        Assert.False(copies.IsCurrent);
        copies.Build(_packages);
        Assert.True(copies.IsCurrent);

        File.Delete(Path.Combine(copies.FolderOf(1), "abre.exe"));
        Assert.False(copies.IsCurrent);
        copies.Build(_packages);

        _box.Put("dados/base.pak", "dados novos do jogo");
        Assert.False(copies.IsCurrent);
        copies.Build(_packages);
        Assert.Equal("dados novos do jogo", File.ReadAllText(Path.Combine(copies.FolderOf(1), "dados", "base.pak")));
    }

    [Fact]
    public void Pasta_de_um_jogador_apagada_a_mao_e_montada_de_novo()
    {
        var copies = Copies;
        copies.Build(_packages);
        Directory.Delete(copies.FolderOf(2), recursive: true);
        Assert.False(copies.IsCurrent);
        copies.Build(_packages);
        Assert.True(copies.IsCurrent);
    }

    [Fact]
    public void Duas_janelas_do_launcher_nao_mexem_ao_mesmo_tempo()
    {
        var copies = Copies;
        var refused = 0;
        copies.Build(_packages, new Now(() =>
        {
            Assert.Equal(InstallFailure.Busy, Assert.Throws<InstallException>(Copies.CleanUp).Failure);
            Assert.Equal(InstallFailure.Busy, Assert.Throws<InstallException>(() => Copies.Build(_packages)).Failure);
            refused++;
        }));
        Assert.Equal(2, refused);
        Assert.True(copies.IsCurrent);
    }

    /// <summary>A marca de só leitura é do arquivo, e o link é o mesmo arquivo.</summary>
    [Fact]
    public void So_leitura_posto_depois_nao_impede_de_tirar_e_fica_no_original()
    {
        var copies = Copies;
        copies.Build(_packages);
        File.SetAttributes(_box.At("dados/grande.pak"), FileAttributes.ReadOnly);
        copies.Build(_packages);
        copies.Remove();
        Assert.False(Directory.Exists(copies.Root));
        Assert.True(File.GetAttributes(_box.At("dados/grande.pak")).HasFlag(FileAttributes.ReadOnly));
    }

    /// <summary>O launcher não impede o jogo de escrever num arquivo grande, mas percebe e avisa.</summary>
    [Fact]
    public void Jogo_que_escreve_num_arquivo_ligado_e_percebido()
    {
        var copies = Copies;
        copies.Build(_packages);
        Assert.False(copies.OriginalChanged);
        File.AppendAllText(Path.Combine(copies.FolderOf(1), "dados", "grande.pak"), "x");
        Assert.True(copies.OriginalChanged);
    }

    private sealed class Now(Action action) : IProgress<double>
    {
        public void Report(double value) => action();
    }

    [Fact]
    public void Falha_no_meio_nao_deixa_pasta_com_cara_de_pronta()
    {
        var copies = Copies;
        copies.Build(_packages);
        // O pacote some no meio da montagem nova: a de antes continua valendo.
        Assert.ThrowsAny<Exception>(() => copies.Build(new Dictionary<string, IPackageContents>()));
        Assert.True(copies.IsCurrent);
        Assert.False(Directory.Exists(copies.Root + ".montando"));

        // Queda de energia: sobra pasta, e a próxima abertura limpa.
        Directory.CreateDirectory(copies.Root + ".montando/1");
        Directory.CreateDirectory(copies.Root + ".saindo/1");
        copies.CleanUp();
        Assert.False(Directory.Exists(copies.Root + ".montando"));
        Assert.False(Directory.Exists(copies.Root + ".saindo"));

        File.WriteAllText(Path.Combine(copies.Root, "sofacoop.json"), "{ meio");
        Assert.False(copies.IsCurrent);
        Assert.Equal(_before, _box.Snapshot());
    }

    [Fact]
    public void Nao_mexe_com_o_jogo_aberto_nem_sem_espaco()
    {
        var copies = Copies;
        _box.Environment.Free = 1;
        Assert.Equal(InstallFailure.NotEnoughSpace, Assert.Throws<InstallException>(() => copies.Build(_packages)).Failure);
        _box.Environment.Free = long.MaxValue;
        copies.Build(_packages);
        _box.Environment.Running = true;
        Assert.Equal(InstallFailure.GameRunning, Assert.Throws<InstallException>(() => copies.Build(_packages)).Failure);
        Assert.Equal(InstallFailure.GameRunning, Assert.Throws<InstallException>(copies.Remove).Failure);
        _box.Environment.Running = false;
        Assert.True(copies.IsCurrent);
    }

    [Fact]
    public void Atalho_de_pasta_dentro_do_jogo_e_recusado()
    {
        Directory.CreateDirectory(Path.Combine(_box.UserPath, "fora"));
        using var link = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", _box.At("atalho"), Path.Combine(_box.UserPath, "fora")]) { CreateNoWindow = true })!;
        link.WaitForExit();
        Assert.True(Directory.Exists(_box.At("atalho")));
        Assert.Equal(InstallFailure.UnsafeLink, Assert.Throws<InstallException>(() => Copies.Build(_packages)).Failure);
        Directory.Delete(_box.At("atalho"));
    }

    /// <summary>O save do jogo normal, na pasta de verdade da pessoa, nunca entra na conta.</summary>
    [Fact]
    public void Saves_de_cada_jogador_ficam_separados_e_tem_copia()
    {
        BackupPathOperation[] saves = [new(BackupRoot.RoamingAppData, SafeRelativePath.Parse("Jogo"))];
        var places = GameCopies.SavesOf(_recipe, saves);
        Assert.Equal(["1/AppData/Roaming/Jogo", "2/AppData/Roaming/Jogo"], places.Select(p => p.Path.Value));
        var environment = GameCopies.EnvironmentFor(_recipe, Users, _box.Environment);
        Assert.Equal([Path.Combine(Users, _recipe.Id)], environment.BackupRootFolders(BackupRoot.RoamingAppData));
        Assert.Same(_box.Environment, GameCopies.EnvironmentFor(_recipe with { Launch = new LaunchInfo(LaunchKind.Steam) }, Users, _box.Environment));

        foreach (var player in new[] { 1, 2 })
        {
            Directory.CreateDirectory(Path.Combine(Copies.UserOf(player), "AppData", "Roaming", "Jogo"));
            File.WriteAllText(Path.Combine(Copies.UserOf(player), "AppData", "Roaming", "Jogo", "save"), $"do {player}");
        }

        var installer = new Installer(_box.StatePath, new GameFolder(_box.GamePath), environment: environment);
        installer.BeginSession(places);
        var kept = Directory.GetFiles(Path.Combine(_box.StatePath), "save", SearchOption.AllDirectories).Where(f => !f.StartsWith(Users, StringComparison.OrdinalIgnoreCase)).Select(File.ReadAllText).Order();
        Assert.Equal(["do 1", "do 2"], kept);
    }

    public void Dispose() => _box.Dispose();
}
