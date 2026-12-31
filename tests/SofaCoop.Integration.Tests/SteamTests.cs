using SofaCoop.Core.Install;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Integration.Tests;

public sealed class SteamTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sofacoop-testes-").FullName;

    private string Steam => Path.Combine(_root, "Steam");
    private string Second => Path.Combine(_root, "Outra Biblioteca");

    public SteamTests()
    {
        Write(Path.Combine(Steam, "steam.exe"), "");
        Write(Path.Combine(Steam, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
                "0" { "path" "{{Escape(Steam)}}" }
                "1" { "path" "Z:\\disco\\removido" }
                "2" { "path" "{{Escape(Second)}}" }
                "3" { "path" "relativo" }
            }
            """);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Acha_o_jogo_em_outra_biblioteca_com_a_build()
    {
        AddGame(Second, 3527290, "PEAK", "4");
        var game = new SteamLibrary(Steam).Find(3527290);
        Assert.Equal(new InstalledGame(3527290, Path.Combine(Second, "steamapps", "common", "PEAK"), "555", true), game);
        Assert.Equal(game, SteamLibrary.FromFolder(game!.Folder + "\\", 3527290));
    }

    [Fact]
    public void Jogo_atualizando_e_marcado_como_incompleto()
    {
        AddGame(Steam, 1, "Jogo", "1026");
        Assert.False(new SteamLibrary(Steam).Find(1)!.FullyInstalled);
    }

    [Fact]
    public void Manifesto_malicioso_cortado_ou_ausente_e_ignorado()
    {
        AddGame(Steam, 1, "../../..", "4");
        Write(Path.Combine(Steam, "steamapps", "appmanifest_2.acf"), "\"AppState\" {");
        var library = new SteamLibrary(Steam);
        Assert.Null(library.Find(1));
        Assert.Null(library.Find(2));
        Assert.Null(library.Find(3));
        Assert.Null(new SteamLibrary(null).Find(1));
    }

    [Fact]
    public void Pasta_apontada_fora_da_Steam_vale_sem_build()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "avulso")).FullName;
        Assert.Equal(new InstalledGame(1, folder, null, true), SteamLibrary.FromFolder(folder, 1));
    }

    [Fact]
    public void Abrir_pela_Steam_usa_lista_de_argumentos_sem_shell()
    {
        using var box = new Sandbox();
        var info = GameLauncher.Prepare(RecipeWith(new LaunchInfo(LaunchKind.Steam)), new GameFolder(box.GamePath), Record(), Steam);
        Assert.Equal(["-applaunch", "999"], info.ArgumentList);
        Assert.Empty(info.Arguments);
        Assert.False(info.UseShellExecute);
        var error = Assert.Throws<LaunchException>(() => GameLauncher.Prepare(RecipeWith(new LaunchInfo(LaunchKind.Steam)), new GameFolder(box.GamePath), Record(), null));
        Assert.Equal(LaunchFailure.SteamNotFound, error.Failure);
    }

    [Fact]
    public void Iniciador_do_mod_so_abre_se_for_o_instalado()
    {
        using var box = new Sandbox();
        var recipe = RecipeWith(new LaunchInfo(LaunchKind.ModLauncher) { Path = Core.SafeRelativePath.Parse("coop.exe") });
        var game = new GameFolder(box.GamePath);
        LaunchFailure Try(InstallRecord record) => Assert.Throws<LaunchException>(() => GameLauncher.Prepare(recipe, game, record, null)).Failure;
        Assert.Equal(LaunchFailure.LauncherMissing, Try(Record()));

        File.Copy(Path.Combine(System.Environment.SystemDirectory, "whoami.exe"), box.At("coop.exe"));
        Assert.Equal(LaunchFailure.LauncherMissing, Try(Record()));
        var record = Record(new FileRecord("coop.exe", FileHash.Compute(box.At("coop.exe")), null, null));
        var info = GameLauncher.Prepare(recipe, game, record, null);
        Assert.Equal(box.GamePath, info.WorkingDirectory);
        info.RedirectStandardOutput = true;
        using (var process = System.Diagnostics.Process.Start(info)!)
        {
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

        // O antivírus pode segurar por um instante um executável que acabou de rodar.
        var limit = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                File.AppendAllText(box.At("coop.exe"), "x");
                break;
            }
            catch (IOException) when (limit.Elapsed < TimeSpan.FromSeconds(10))
            {
                Thread.Sleep(50);
            }
        }

        Assert.Equal(LaunchFailure.LauncherChanged, Try(record));
    }

    private static Task<string?> NoProblem(System.Diagnostics.Process copy) => Task.FromResult<string?>(null);

    [Fact]
    public async Task Varias_copias_abrem_de_verdade_com_os_argumentos_de_cada_jogador()
    {
        using var box = new Sandbox();
        File.Copy(Path.Combine(System.Environment.SystemDirectory, "whoami.exe"), box.At("Jogo.exe"), overwrite: true);
        box.Put("mod.dll", "mod");
        var recipe = RecipeWith(new LaunchInfo(LaunchKind.MultiInstance) { Arguments = ["{player}", "--split-nome={player}", "{device}", "{x}", "{room}"] });
        var game = new GameFolder(box.GamePath);
        var record = Record(new FileRecord("mod.dll", "", null, null));
        var copies = InstanceLauncher.Prepare(recipe, game, record, [new("gamepad0", 0), new("kbm", null)], new Core.Launch.ScreenArea(0, 0, 1920, 1080), null);
        Assert.Equal(["1", "--split-nome=1", "gamepad0", "0"], copies[0].Start.ArgumentList.Take(4));
        Assert.Equal(["2", "--split-nome=2", "kbm", "960"], copies[1].Start.ArgumentList.Take(4));
        Assert.Equal(copies[0].Start.ArgumentList[4], copies[1].Start.ArgumentList[4]);
        Assert.All(copies, c => Assert.False(c.Start.UseShellExecute));
        // O whoami fecha na hora: é o caso da cópia que não fica aberta.
        var closed = await Assert.ThrowsAsync<LaunchException>(() => InstanceLauncher.OpenAsync(copies, NoProblem, default, TimeSpan.FromSeconds(20), default));
        Assert.Equal(LaunchFailure.CopyClosed, closed.Failure);

        File.Delete(box.At("mod.dll"));
        Assert.Equal(LaunchFailure.LauncherMissing, Assert.Throws<LaunchException>(() => InstanceLauncher.Prepare(recipe, game, record, [new("kbm", null)], default, null)).Failure);
    }

    [Fact]
    public async Task Copias_que_ficam_abertas_dao_certo_e_uma_que_fecha_derruba_as_outras()
    {
        using var box = new Sandbox();
        // Nome próprio, para o teste só enxergar os processos dele.
        var name = "copia" + Guid.NewGuid().ToString("N")[..8];
        File.Copy(Path.Combine(System.Environment.SystemDirectory, "PING.EXE"), box.At(name + ".exe"));
        GameCopy Copy(string count) => new(new(box.At(name + ".exe"), ["-n", count, "127.0.0.1"]) { UseShellExecute = false, CreateNoWindow = true }, new Core.Launch.PlayerDevice(Core.Launch.PlayerDevice.Keyboard, null));
        List<System.Diagnostics.Process> Alive() => [.. System.Diagnostics.Process.GetProcessesByName(name).Where(p => !p.HasExited)];
        var wait = TimeSpan.FromMilliseconds(300);
        // A pausa longa do caso que falha não atrasa: ela acaba assim que a cópia fecha.
        try
        {
            var closed = await InstanceLauncher.OpenAsync([Copy("60"), Copy("60")], NoProblem, wait, wait, wait);
            Assert.False(closed.IsCompleted);
            Assert.Equal(2, System.Diagnostics.Process.GetProcessesByName(name).Length);
            await Assert.ThrowsAsync<LaunchException>(() => InstanceLauncher.OpenAsync([Copy("1"), Copy("60")], NoProblem, wait, TimeSpan.FromSeconds(20), wait));
            await Assert.ThrowsAsync<LaunchException>(() => InstanceLauncher.OpenAsync([Copy("60"), Copy("1")], NoProblem, wait, wait, TimeSpan.FromSeconds(20)));
            // Com o PC carregado, o Windows ainda lista por um tempo quem já terminou. Só conta quem está vivo.
            var limit = System.Diagnostics.Stopwatch.StartNew();
            while (Alive().Count > 2 && limit.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(100, TestContext.Current.CancellationToken);
            var open = Alive();
            Assert.Equal(2, open.Count);
            foreach (var process in open) process.Kill();
            await closed.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
        finally
        {
            foreach (var process in Alive())
            {
                process.Kill();
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>O jogo segura uma trava com nome para recusar a segunda cópia.</summary>
    [Fact]
    public async Task Trava_de_uma_copia_so_e_solta_pelo_nome()
    {
        var (name, other) = ("SofaCoop" + Guid.NewGuid().ToString("N"), "Outra" + Guid.NewGuid().ToString("N"));
        using var holder = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", ["-NoProfile", "-Command", $"$a=New-Object Threading.Mutex($false,'{name}');$b=New-Object Threading.Mutex($false,'{other}');Start-Sleep 60"]) { CreateNoWindow = true })!;
        try
        {
            static bool Held(string mutex)
            {
                if (!Mutex.TryOpenExisting(mutex, out var found)) return false;
                found.Dispose();
                return true;
            }

            var limit = System.Diagnostics.Stopwatch.StartNew();
            while (!Held(other) && limit.Elapsed < TimeSpan.FromSeconds(30)) await Task.Delay(50, TestContext.Current.CancellationToken);
            Assert.True(Held(name));
            Assert.False(NamedLock.Release(holder.Id, name[..^1]));
            Assert.True(NamedLock.Release(holder.Id, name));
            Assert.False(Held(name));
            Assert.True(Held(other));
            Assert.False(NamedLock.Release(holder.Id, name));
        }
        finally
        {
            holder.Kill();
        }

        Assert.False(NamedLock.Release(0, name));
    }

    /// <summary>Mudar uma janela espera ela responder. Um jogo travado não pode prender o launcher.</summary>
    [Fact]
    public async Task Janela_travada_nao_prende_a_abertura()
    {
        // Fora da tela, sem tirar o foco de ninguém, e nunca responde.
        const string Script = """
            Add-Type -AssemblyName System.Windows.Forms
            Add-Type -Namespace T -Name W -MemberDefinition '[DllImport("user32.dll")] public static extern bool ShowWindow(System.IntPtr h, int c); [DllImport("kernel32.dll")] public static extern void Sleep(int ms);'
            $f = New-Object Windows.Forms.Form -Property @{ StartPosition = 'Manual'; Left = -20000; Top = -20000 }
            [void][T.W]::ShowWindow($f.Handle, 4)
            # Start-Sleep continuaria respondendo às mensagens da janela.
            [T.W]::Sleep(90000)
            """;
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe", ["-NoProfile", "-EncodedCommand", Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(Script))]) { UseShellExecute = false, CreateNoWindow = true };
        var copy = new GameCopy(start, new Core.Launch.PlayerDevice(Core.Launch.PlayerDevice.Keyboard, null)) { Executable = "powershell.exe", Area = new(-20000, -20000, 300, 200) };
        System.Diagnostics.Process? opened = null;
        try
        {
            var opening = Task.Run(() => InstanceLauncher.OpenAsync([copy], p =>
            {
                opened = System.Diagnostics.Process.GetProcessById(p.Id);
                return Task.FromResult<string?>(null);
            }, TimeSpan.FromSeconds(40), TimeSpan.Zero, TimeSpan.FromSeconds(1)));
            await opening.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
            opened!.Refresh();
            Assert.NotEqual(0, opened.MainWindowHandle);
        }
        finally
        {
            opened?.Kill();
            opened?.Dispose();
        }
    }

    /// <summary>O iniciador do mod abre o jogo e fecha: quem conta é o jogo, e o da pasta certa.</summary>
    [Fact]
    public async Task Jogo_aberto_pelo_iniciador_do_mod_e_encontrado()
    {
        using var box = new Sandbox();
        var name = "copia" + Guid.NewGuid().ToString("N")[..8];
        var found = new List<System.Diagnostics.Process>();
        try
        {
            foreach (var player in new[] { "1", "2" })
            {
                var game = Path.GetFullPath(box.At($"{player}/{name}.exe"));
                Directory.CreateDirectory(Path.GetDirectoryName(game)!);
                File.Copy(Path.Combine(System.Environment.SystemDirectory, "PING.EXE"), game);
                var copy = new GameCopy(new("cmd.exe", ["/c", "start", "/b", "", game, "-n", "60", "127.0.0.1"]) { UseShellExecute = false, CreateNoWindow = true }, new Core.Launch.PlayerDevice(Core.Launch.PlayerDevice.Keyboard, null)) { Executable = game };
                found.Add(await InstanceLauncher.StartGameAsync(copy, TimeSpan.FromSeconds(60)));
                Assert.Equal(game, found[^1].MainModule!.FileName, ignoreCase: true);
            }

            var missing = new GameCopy(new("cmd.exe", ["/c", "exit"]) { UseShellExecute = false, CreateNoWindow = true }, new Core.Launch.PlayerDevice(Core.Launch.PlayerDevice.Keyboard, null)) { Executable = box.At("nada.exe") };
            Assert.Equal(LaunchFailure.CopyClosed, (await Assert.ThrowsAsync<LaunchException>(() => InstanceLauncher.StartGameAsync(missing, TimeSpan.FromMilliseconds(200)))).Failure);
        }
        finally
        {
            foreach (var process in System.Diagnostics.Process.GetProcessesByName(name).Where(p => !p.HasExited))
            {
                process.Kill();
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }

            foreach (var process in found) process.Dispose();
        }
    }

    [Fact]
    public void Jogos_conhecidos_juntam_instalados_e_imagens_da_biblioteca()
    {
        using var box = new Sandbox();
        var steam = Path.Combine(box.StatePath, "SteamConhecida");
        Write(Path.Combine(steam, "steamapps", "appmanifest_10.acf"), "");
        Write(Path.Combine(steam, "appcache", "librarycache", "20", "x.jpg"), "");
        Write(Path.Combine(steam, "appcache", "librarycache", "30_library_600x900.jpg"), "");
        Write(Path.Combine(steam, "appcache", "librarycache", "assets.vdf"), "");
        Assert.Equal([10u, 20u, 30u], new SteamLibrary(steam).KnownApps().Order());
        Assert.Empty(new SteamLibrary(null).KnownApps());
        Assert.Empty(new SteamLibrary(Path.Combine(steam, "nada")).KnownApps());
    }

    private static Recipe RecipeWith(LaunchInfo launch)
    {
        using var box = new Sandbox();
        return box.StandardMod().Plan.Recipe with { Launch = launch };
    }

    private static InstallRecord Record(params FileRecord[] files) => new(1, "x", "x", null, DateTimeOffset.UnixEpoch, files, [], []);

    private static string Escape(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

    private static void AddGame(string library, uint id, string folder, string flags)
    {
        Write(Path.Combine(library, "steamapps", $"appmanifest_{id}.acf"),
            $$"""
            "AppState" { "appid" "{{id}}" "StateFlags" "{{flags}}" "installdir" "{{folder}}" "buildid" "555" }
            """);
        Directory.CreateDirectory(Path.Combine(library, "steamapps", "common", folder));
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
