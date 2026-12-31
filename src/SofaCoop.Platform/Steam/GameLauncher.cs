using System.Diagnostics;
using System.Globalization;
using SofaCoop.Core.Install;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Steam;

public enum LaunchFailure
{
    SteamNotFound,

    /// <summary>O iniciador do mod não é o que o launcher instalou.</summary>
    LauncherChanged,
    LauncherMissing,

    /// <summary>Já há cópia aberta; abrir mais misturaria as salas.</summary>
    AlreadyOpen,

    /// <summary>A Steam estava fechada e acabou de ser aberta.</summary>
    SteamStarting,

    /// <summary>A Steam está aberta, mas ninguém entrou numa conta.</summary>
    SteamSignedOut,

    /// <summary>Uma das cópias fechou logo depois de abrir.</summary>
    CopyClosed,

    /// <summary>Não deu para garantir que o aparelho de um não mexe na tela do outro.</summary>
    NotIsolated,
}

/// <param name="reason">Só para o registro.</param>
public sealed class LaunchException(LaunchFailure failure, string? reason = null) : Exception(reason is null ? failure.ToString() : $"{failure}: {reason}")
{
    public LaunchFailure Failure { get; } = failure;
}

public static class GameLauncher
{
    /// <summary>Argumentos vão em lista, nunca concatenados, e nada passa por um shell.</summary>
    /// <param name="extra">Argumentos do jogo, só quando quem abre é a Steam.</param>
    public static ProcessStartInfo Prepare(Recipe recipe, GameFolder game, InstallRecord record, string? steamFolder, IReadOnlyList<string>? extra = null)
    {
        if (recipe.Launch.Kind == LaunchKind.Steam)
        {
            var steam = steamFolder is null ? null : Path.Combine(steamFolder, "steam.exe");
            if (!File.Exists(steam)) throw new LaunchException(LaunchFailure.SteamNotFound);
            // Sem a DLL do mod, o jogo abriria normal, sem coop e sem aviso.
            if (!record.Files.All(f => File.Exists(Path.Combine(game.Root, f.Path)))) throw new LaunchException(LaunchFailure.LauncherMissing);
            return new ProcessStartInfo(steam, ["-applaunch", recipe.Game.SteamAppId.ToString(CultureInfo.InvariantCulture), .. extra ?? []]) { UseShellExecute = false };
        }

        var relative = recipe.Launch.Path!;
        var path = game.Resolve(relative);
        var installed = record.Files.FirstOrDefault(f => f.Path.Equals(relative.Value, StringComparison.OrdinalIgnoreCase));
        if (installed is null || !File.Exists(path)) throw new LaunchException(LaunchFailure.LauncherMissing);
        if (FileHash.Compute(path) != installed.NewSha256) throw new LaunchException(LaunchFailure.LauncherChanged);
        return new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = game.Root };
    }

    /// <summary>A divisão que está na configuração do mod. Sem arquivo ou sem o valor, é a padrão.</summary>
    public static SplitLayout ReadLayout(LayoutSetting setting, GameFolder game)
    {
        var path = game.Resolve(setting.File);
        if (!File.Exists(path)) return SplitLayout.Standard;
        var value = ConfigEditor.GetIni(ConfigEditor.Decode(File.ReadAllBytes(path)), setting.Section, setting.Key);
        return setting.Alternate.Equals(value, StringComparison.OrdinalIgnoreCase) ? SplitLayout.Alternate : SplitLayout.Standard;
    }

    /// <summary>Escreve a divisão da tela na configuração do mod, sem mexer no resto do arquivo.</summary>
    public static void WriteLayout(LayoutSetting setting, GameFolder game, SplitLayout layout)
    {
        var path = game.Resolve(setting.File);
        var current = File.Exists(path) ? File.ReadAllBytes(path) : [];
        var value = layout == SplitLayout.Alternate ? setting.Alternate : setting.Standard;
        var updated = ConfigEditor.Encode(ConfigEditor.SetIni(ConfigEditor.Decode(current), setting.Section, setting.Key, value), current);
        if (updated.AsSpan().SequenceEqual(current)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + ".tmp", updated);
        File.Move(path + ".tmp", path, overwrite: true);
    }

    /// <summary>Encerra o jogo deste caminho exato. Só para o teste automático, que confere antes que ele estava fechado.</summary>
    public static void Close(string executable)
    {
        while (InstanceLauncher.FindRunning(executable) is { } game)
        {
            using (game)
            {
                InstanceLauncher.TryKill(game);
                if (!game.WaitForExit(TimeSpan.FromSeconds(10))) return;
            }
        }
    }

    public static void Start(ProcessStartInfo info)
    {
        using var _ = Process.Start(info);
    }
}
