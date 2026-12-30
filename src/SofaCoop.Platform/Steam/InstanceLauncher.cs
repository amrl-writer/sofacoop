using System.ComponentModel;
using System.Diagnostics;
using SofaCoop.Core;
using SofaCoop.Core.Install;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Isolation;

namespace SofaCoop.Platform.Steam;

/// <summary>Uma cópia pronta para abrir e o aparelho de quem joga nela.</summary>
public sealed record GameCopy(ProcessStartInfo Start, PlayerDevice Device);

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

    /// <returns>Uma tarefa que termina quando todas as cópias fecharem.</returns>
    /// <param name="readPads">O mesmo leitor da tela, para os números dos controles serem os mesmos.</param>
    public static Task<Task> StartAsync(IReadOnlyList<GameCopy> copies, Func<IReadOnlyList<PadState>> readPads) => StartAsync(copies, readPads, WindowTimeout, BetweenCopies, AfterLast);

    internal static async Task<Task> StartAsync(IReadOnlyList<GameCopy> copies, Func<IReadOnlyList<PadState>> readPads, TimeSpan windowTimeout, TimeSpan between, TimeSpan afterLast)
    {
        var isolation = InputIsolation.TryCreate(copies, readPads) ?? throw new LaunchException(LaunchFailure.NotIsolated, "nenhuma DLL serve neste jogo");
        try
        {
            var closed = await OpenAsync([.. copies.Select(c => c.Start)], p => isolation.FindProblemAsync(p, CheckTimeout), windowTimeout, between, afterLast).ConfigureAwait(false);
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

    /// <summary>Tira da pasta do jogo a DLL de isolamento que uma queda de energia tenha deixado.</summary>
    public static void CleanUp(string executable)
    {
        if (Path.GetDirectoryName(executable) is { } folder && Directory.Exists(folder)) StandIn.RemoveFrom(folder);
    }

    /// <summary>
    /// Uma de cada vez: a cópia seguinte só abre depois que a janela da anterior aparece.
    /// Ou ficam todas abertas, ou nenhuma: se uma fecha ou não confirma o isolamento, as que esta chamada abriu são encerradas.
    /// </summary>
    internal static async Task<Task> OpenAsync(IReadOnlyList<ProcessStartInfo> copies, Func<Process, Task<string?>> findProblem, TimeSpan windowTimeout, TimeSpan between, TimeSpan afterLast)
    {
        var opened = new List<Process>();
        try
        {
            foreach (var copy in copies)
            {
                var process = Process.Start(copy) ?? throw new LaunchException(LaunchFailure.CopyClosed);
                opened.Add(process);
                await CheckAsync(process).ConfigureAwait(false);
                var limit = Stopwatch.StartNew();
                while (limit.Elapsed < windowTimeout && !process.HasExited)
                {
                    process.Refresh();
                    if (process.MainWindowHandle != 0) break;
                    await Task.Delay(100).ConfigureAwait(false);
                }

                var pause = Stopwatch.StartNew();
                var wait = opened.Count == copies.Count ? afterLast : between;
                while (pause.Elapsed < wait && !opened.Any(p => p.HasExited)) await Task.Delay(50).ConfigureAwait(false);
                if (opened.Any(p => p.HasExited)) throw new LaunchException(LaunchFailure.CopyClosed);
            }

            // De novo no fim: o jogo carrega partes dele depois de abrir.
            foreach (var process in opened) await CheckAsync(process).ConfigureAwait(false);
            return WaitAllAsync(opened);
        }
        catch
        {
            foreach (var process in opened) TryKill(process);
            // Encerrar não é na hora. Sem esperar, tentar de novo diria que o jogo já está aberto.
            await Task.WhenAny(Task.WhenAll(opened.Select(p => p.WaitForExitAsync())), Task.Delay(TimeSpan.FromSeconds(10))).ConfigureAwait(false);
            foreach (var process in opened) process.Dispose();
            throw;
        }

        async Task CheckAsync(Process process)
        {
            if (await findProblem(process).ConfigureAwait(false) is not { } problem) return;
            throw process.HasExited ? new LaunchException(LaunchFailure.CopyClosed) : new LaunchException(LaunchFailure.NotIsolated, problem);
        }
    }

    private static async Task WaitAllAsync(List<Process> copies)
    {
        await Task.WhenAll(copies.Select(p => p.WaitForExitAsync())).ConfigureAwait(false);
        foreach (var process in copies) process.Dispose();
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // Já estava fechando. As outras ainda precisam ser encerradas.
        }
    }
}
