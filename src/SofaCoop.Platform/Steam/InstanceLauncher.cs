using System.Diagnostics;
using SofaCoop.Core.Install;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Steam;

/// <summary>Abre uma cópia do jogo por jogador, cada uma no seu pedaço da tela.</summary>
public static class InstanceLauncher
{
    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan BetweenCopies = TimeSpan.FromSeconds(1.5);

    public static IReadOnlyList<ProcessStartInfo> Prepare(Recipe recipe, GameFolder game, InstallRecord record, IReadOnlyList<string> devices, ScreenArea screen, string? photonAppId)
    {
        var executable = game.Resolve(recipe.Game.Executable);
        // Sem o mod no lugar, as cópias abririam como jogos normais, uma por cima da outra.
        if (!File.Exists(executable) || !record.Files.All(f => File.Exists(Path.Combine(game.Root, f.Path)))) throw new LaunchException(LaunchFailure.LauncherMissing);
        var areas = InstanceLayout.Split(screen, devices.Count);
        var room = $"SOFACOOP_{Guid.NewGuid():N}";
        return devices.Select((device, i) =>
        {
            var arguments = InstanceArguments.Expand(recipe.Launch.Arguments, new InstanceContext(i + 1, devices.Count, device, areas[i], room, photonAppId));
            return new ProcessStartInfo(executable, arguments) { UseShellExecute = false, WorkingDirectory = game.Root };
        }).ToList();
    }

    /// <summary>Uma de cada vez: a cópia seguinte só abre depois que a janela da anterior aparece.</summary>
    public static async Task StartAsync(IReadOnlyList<ProcessStartInfo> copies)
    {
        foreach (var copy in copies)
        {
            using var process = Process.Start(copy) ?? throw new InvalidOperationException("o Windows não abriu o jogo");
            var limit = Stopwatch.StartNew();
            while (limit.Elapsed < WindowTimeout && !process.HasExited)
            {
                process.Refresh();
                if (process.MainWindowHandle != 0) break;
                await Task.Delay(250).ConfigureAwait(false);
            }

            await Task.Delay(BetweenCopies).ConfigureAwait(false);
        }
    }
}
