using System.ComponentModel;
using System.Diagnostics;
using SofaCoop.Core;
using SofaCoop.Core.Install;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.Isolation;

namespace SofaCoop.Platform.Steam;

/// <summary>Uma cópia pronta para abrir e o aparelho de quem joga nela.</summary>
public sealed record GameCopy(ProcessStartInfo Start, PlayerDevice Device)
{
    /// <summary>O jogo em si. Diferente do que se abre quando o mod tem um iniciador, que abre o jogo e fecha.</summary>
    public string Executable { get; init; } = Start.FileName;

    /// <summary>Travas que esta cópia segura e que impediriam a próxima de abrir.</summary>
    public IReadOnlyList<string> Locks { get; init; } = [];

    /// <summary>O pedaço da tela desta pessoa. Nulo quando o próprio jogo se posiciona, pelos argumentos.</summary>
    public ScreenArea? Area { get; init; }

    /// <summary>Proporção da imagem dentro do pedaço.</summary>
    public string? Aspect { get; init; }

    /// <summary>O nome que o SofaCoop escreve quando a pessoa pede.</summary>
    public string? Name { get; init; }
}

/// <summary>Abre uma cópia do jogo por jogador, cada uma no seu pedaço da tela.</summary>
public static class InstanceLauncher
{
    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan BetweenCopies = TimeSpan.FromSeconds(1.5);

    /// <summary>Vigia extra depois da última: a Steam pode fechar uma cópia segundos depois de a janela aparecer.</summary>
    private static readonly TimeSpan AfterLast = TimeSpan.FromSeconds(8);

    /// <summary>O antivírus pode segurar o jogo na primeira vez que ele abre.</summary>
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(30);

    public static IReadOnlyList<GameCopy> Prepare(Recipe recipe, GameFolder game, InstallRecord record, IReadOnlyList<PlayerDevice> devices, ScreenArea screen, string? photonAppId, SplitLayout layout = SplitLayout.Standard)
    {
        var executable = game.Resolve(recipe.Game.Executable);
        // Sem o mod no lugar, as cópias abririam como jogos normais, uma por cima da outra.
        if (!File.Exists(executable) || !record.Files.All(f => File.Exists(Path.Combine(game.Root, f.Path)))) throw new LaunchException(LaunchFailure.LauncherMissing);
        var areas = InstanceLayout.Split(screen, devices.Count, layout);
        var room = $"SOFACOOP_{Guid.NewGuid():N}";
        return devices.Select((device, i) =>
        {
            var arguments = InstanceArguments.Expand(recipe.Launch.Arguments, new InstanceContext(i + 1, devices.Count, device.Device, areas[i], room, photonAppId));
            return new GameCopy(new ProcessStartInfo(executable, arguments) { UseShellExecute = false, WorkingDirectory = game.Root }, device);
        }).ToList();
    }

    /// <summary>O mesmo, quando cada pessoa tem a própria pasta do jogo.</summary>
    public static IReadOnlyList<GameCopy> Prepare(Recipe recipe, GameCopies folders, IReadOnlyList<PlayerDevice> devices, ScreenArea screen, SplitLayout layout = SplitLayout.Standard)
    {
        var setup = recipe.Launch.Copies!;
        var areas = InstanceLayout.Split(screen, devices.Count, layout);
        var room = Guid.NewGuid().ToString("N");
        return devices.Select((device, i) => new GameCopy(folders.Prepare(new InstanceContext(i + 1, devices.Count, device.Device, areas[i], room, null)), device)
        {
            Executable = Path.GetFullPath(Path.Combine(folders.FolderOf(i + 1), recipe.Game.Executable.Value)),
            Locks = setup.Locks,
            Area = areas[i],
            Aspect = setup.Aspect,
            Name = setup.TypesName ? $"Jogador {i + 1}" : null,
        }).ToList();
    }

    /// <returns>Uma tarefa que termina quando todas as cópias fecharem.</returns>
    /// <param name="readPads">O mesmo leitor da tela, para os números dos controles serem os mesmos.</param>
    public static Task<Task> StartAsync(IReadOnlyList<GameCopy> copies, Func<IReadOnlyList<PadState>> readPads) => StartAsync(copies, readPads, WindowTimeout, BetweenCopies, AfterLast);

    internal static async Task<Task> StartAsync(IReadOnlyList<GameCopy> copies, Func<IReadOnlyList<PadState>> readPads, TimeSpan windowTimeout, TimeSpan between, TimeSpan afterLast)
    {
        var isolation = InputIsolation.TryCreate(copies, readPads) ?? throw new LaunchException(LaunchFailure.NotIsolated, "nenhuma DLL serve neste jogo");
        try
        {
            var closed = await OpenAsync(copies, p => isolation.FindProblemAsync(p, CheckTimeout), windowTimeout, between, afterLast).ConfigureAwait(false);
            return EndAsync(closed, isolation);
        }
        catch
        {
            isolation.Dispose();
            throw;
        }

        static async Task EndAsync(Task closed, InputIsolation isolation)
        {
            using (isolation) await closed.ConfigureAwait(false);
        }
    }

    /// <summary>Abre as cópias, testa os controles com botões simulados e fecha tudo (ADR 0020).</summary>
    public static async Task<SelfTestEnd> TestAsync(IReadOnlyList<GameCopy> copies, SelfTest setup, Action<string> log)
    {
        var pads = new SimulatedPads(copies.Count);
        var games = new List<Process>();
        using var isolation = InputIsolation.TryCreate(copies, pads.Read) ?? throw new LaunchException(LaunchFailure.NotIsolated, "nenhuma DLL serve neste jogo");
        try
        {
            var closed = await OpenAsync(copies, p => isolation.FindProblemAsync(p, CheckTimeout), WindowTimeout, BetweenCopies, AfterLast, Keep).ConfigureAwait(false);
            try
            {
                return await new ScreenTest(setup, copies.Count, pads, LookAsync, Task.Delay, log).RunAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is TimeoutException or LaunchException { Failure: LaunchFailure.CopyClosed })
            {
                // Abriu e isolou. Fechar ou travar aqui pode ser culpa dos botões do teste, e não impede de jogar.
                log($"teste: interrompido, {(ex is TimeoutException ? "a janela travou" : "uma cópia fechou")}");
                return SelfTestEnd.Unclear;
            }
            finally
            {
                foreach (var game in games) TryKill(game);
                await Task.WhenAny(Task.WhenAll(games.Select(g => g.WaitForExitAsync()).Append(closed)), Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            }
        }
        finally
        {
            foreach (var game in games) game.Dispose();
        }

        // Um objeto só do teste: o outro é descartado quando a cópia fecha.
        void Keep(Process process)
        {
            try
            {
                var own = Process.GetProcessById(process.Id);
                games.Add(own);
                _ = own.SafeHandle;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                throw new LaunchException(LaunchFailure.CopyClosed);
            }
        }

        Task<byte[]?> LookAsync(int player)
        {
            var game = games[player];
            if (game.HasExited) throw new LaunchException(LaunchFailure.CopyClosed);
            game.Refresh();
            return WindowCamera.LookAsync(game.MainWindowHandle);
        }
    }

    /// <summary>Tira da pasta do jogo a DLL de isolamento que uma queda de energia tenha deixado.</summary>
    public static void CleanUp(string executable)
    {
        if (Path.GetDirectoryName(executable) is { } folder && Directory.Exists(folder)) StandIn.RemoveFrom(folder);
    }

    /// <summary>
    /// Uma de cada vez: a cópia seguinte só abre depois que a janela da anterior aparece.
    /// Ou ficam todas abertas, ou nenhuma: se uma fecha ou não confirma o isolamento, as que esta chamada abriu são encerradas.
    /// </summary>
    internal static async Task<Task> OpenAsync(IReadOnlyList<GameCopy> copies, Func<Process, Task<string?>> findProblem, TimeSpan windowTimeout, TimeSpan between, TimeSpan afterLast, Action<Process>? started = null)
    {
        var opened = new List<Process>();
        var areas = copies.Select(c => c.Area).OfType<ScreenArea>().ToList();
        Backdrop? backdrop = null;
        var placing = new Task<nint>?[copies.Count];
        try
        {
            foreach (var copy in copies)
            {
                var process = await StartGameAsync(copy, windowTimeout).ConfigureAwait(false);
                opened.Add(process);
                started?.Invoke(process);
                await CheckAsync(process).ConfigureAwait(false);
                var limit = Stopwatch.StartNew();
                while (limit.Elapsed < windowTimeout && !process.HasExited)
                {
                    process.Refresh();
                    if (process.MainWindowHandle != 0) break;
                    await Task.Delay(100).ConfigureAwait(false);
                }

                Place();
                if (opened.Count < copies.Count) await ReleaseLocksAsync(process, copy.Locks, windowTimeout, Place).ConfigureAwait(false);
                var pause = Stopwatch.StartNew();
                var wait = opened.Count == copies.Count ? afterLast : between;
                while (pause.Elapsed < wait && !opened.Any(p => p.HasExited))
                {
                    Place();
                    await Task.Delay(50).ConfigureAwait(false);
                }

                if (opened.Any(p => p.HasExited)) throw new LaunchException(LaunchFailure.CopyClosed);
            }

            // De novo no fim: o jogo carrega partes dele depois de abrir.
            foreach (var process in opened) await CheckAsync(process).ConfigureAwait(false);
            return WaitAllAsync(opened, backdrop);
        }
        catch
        {
            backdrop?.Dispose();
            foreach (var process in opened) TryKill(process);
            // Encerrar não é na hora. Sem esperar, tentar de novo diria que o jogo já está aberto.
            await Task.WhenAny(Task.WhenAll(opened.Select(p => p.WaitForExitAsync())), Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            foreach (var process in opened) process.Dispose();
            throw;
        }

        void Place()
        {
            for (var i = 0; i < opened.Count; i++)
            {
                // Um jogo carregando demora a responder. Espera por ele fora daqui, para um jogo travado não prender o launcher.
                if (copies[i].Area is not { } area || placing[i] is { IsCompleted: false }) continue;
                // Só agora, para não esconder o aviso de que o jogo está abrindo. As próximas janelas nascem por cima.
                if (placing[i] is { IsCompletedSuccessfully: true, Result: not 0 and var window }) backdrop ??= new Backdrop(Backdrop.Around(areas), window);
                var (id, place) = (opened[i].Id, InstanceLayout.Fit(area, copies[i].Aspect));
                placing[i] = Task.Run(() => WindowPlacer.Place(id, place));
            }
        }

        async Task CheckAsync(Process process)
        {
            if (await findProblem(process).ConfigureAwait(false) is not { } problem) return;
            throw process.HasExited ? new LaunchException(LaunchFailure.CopyClosed) : new LaunchException(LaunchFailure.NotIsolated, problem);
        }
    }

    internal static async Task<Process> StartGameAsync(GameCopy copy, TimeSpan timeout)
    {
        var started = Process.Start(copy.Start) ?? throw new LaunchException(LaunchFailure.CopyClosed);
        if (string.Equals(copy.Executable, copy.Start.FileName, StringComparison.OrdinalIgnoreCase)) return started;
        using (started)
        {
            for (var limit = Stopwatch.StartNew(); limit.Elapsed < timeout; await Task.Delay(20).ConfigureAwait(false))
                if (FindRunning(copy.Executable) is { } game) return game;
            TryKill(started);
            throw new LaunchException(LaunchFailure.CopyClosed);
        }
    }

    internal static Process? FindRunning(string executable)
    {
        Process? found = null;
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable)))
        {
            if (found is null && IsAt(process, executable)) found = process;
            else process.Dispose();
        }

        return found;

        static bool IsAt(Process process, string executable)
        {
            try
            {
                return string.Equals(process.MainModule?.FileName, executable, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                // Ainda abrindo, ou já fechando.
                return false;
            }
        }
    }

    /// <summary>O jogo cria a trava depois de a janela aparecer. Se ela não vier, a próxima cópia fecha sozinha e a tela explica.</summary>
    private static async Task ReleaseLocksAsync(Process process, IReadOnlyList<string> locks, TimeSpan timeout, Action whileWaiting)
    {
        var pending = locks.ToList();
        for (var limit = Stopwatch.StartNew(); pending.Count > 0 && limit.Elapsed < timeout && !process.HasExited; await Task.Delay(300).ConfigureAwait(false))
        {
            whileWaiting();
            pending.RemoveAll(name => NamedLock.Release(process.Id, name));
        }
    }

    private static async Task WaitAllAsync(List<Process> copies, Backdrop? backdrop)
    {
        using var _ = backdrop;
        await Task.WhenAll(copies.Select(p => p.WaitForExitAsync())).ConfigureAwait(false);
        foreach (var process in copies) process.Dispose();
    }

    internal static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or AggregateException)
        {
            // Já estava fechando. As outras ainda precisam ser encerradas.
        }
    }
}
