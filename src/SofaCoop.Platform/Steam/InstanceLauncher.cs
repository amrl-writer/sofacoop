using System.ComponentModel;
using System.Diagnostics;
using SofaCoop.Core.Install;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Steam;

/// <summary>Abre uma cópia do jogo por jogador, cada uma no seu pedaço da tela.</summary>
public static class InstanceLauncher
{
    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan BetweenCopies = TimeSpan.FromSeconds(1.5);

    /// <summary>Vigia extra depois da última: a Steam pode fechar uma cópia segundos depois de a janela aparecer.</summary>
    private static readonly TimeSpan AfterLast = TimeSpan.FromSeconds(8);

    public static IReadOnlyList<ProcessStartInfo> Prepare(Recipe recipe, GameFolder game, InstallRecord record, IReadOnlyList<string> devices, ScreenArea screen, string? photonAppId, SplitLayout layout = SplitLayout.Standard)
    {
        var executable = game.Resolve(recipe.Game.Executable);
        // Sem o mod no lugar, as cópias abririam como jogos normais, uma por cima da outra.
        if (!File.Exists(executable) || !record.Files.All(f => File.Exists(Path.Combine(game.Root, f.Path)))) throw new LaunchException(LaunchFailure.LauncherMissing);
        var areas = InstanceLayout.Split(screen, devices.Count, layout);
        var room = $"SOFACOOP_{Guid.NewGuid():N}";
        return devices.Select((device, i) =>
        {
            var arguments = InstanceArguments.Expand(recipe.Launch.Arguments, new InstanceContext(i + 1, devices.Count, device, areas[i], room, photonAppId));
            return new ProcessStartInfo(executable, arguments) { UseShellExecute = false, WorkingDirectory = game.Root };
        }).ToList();
    }

    /// <returns>Uma tarefa que termina quando todas as cópias fecharem.</returns>
    public static Task<Task> StartAsync(IReadOnlyList<ProcessStartInfo> copies) => StartAsync(copies, WindowTimeout, BetweenCopies, AfterLast);

    /// <summary>
    /// Uma de cada vez: a cópia seguinte só abre depois que a janela da anterior aparece.
    /// Ou ficam todas abertas, ou nenhuma: se uma fecha, as que esta chamada abriu são encerradas.
    /// </summary>
    internal static async Task<Task> StartAsync(IReadOnlyList<ProcessStartInfo> copies, TimeSpan windowTimeout, TimeSpan between, TimeSpan afterLast)
    {
        var opened = new List<Process>();
        try
        {
            foreach (var copy in copies)
            {
                var process = Process.Start(copy) ?? throw new LaunchException(LaunchFailure.CopyClosed);
                opened.Add(process);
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
            process.Kill();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // Já estava fechando. As outras ainda precisam ser encerradas.
        }
    }
}
