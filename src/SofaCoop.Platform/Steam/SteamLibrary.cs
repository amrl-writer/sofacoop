using Microsoft.Win32;
using SofaCoop.Core;
using SofaCoop.Core.Steam;

namespace SofaCoop.Platform.Steam;

/// <param name="Build">Identificador da versão instalada. Nulo quando não dá para saber.</param>
/// <param name="FullyInstalled">Falso durante download ou atualização.</param>
public sealed record InstalledGame(uint AppId, string Folder, string? Build, bool FullyInstalled);

/// <summary>Lê a instalação da Steam. Só leitura.</summary>
public sealed class SteamLibrary(string? steamFolder)
{
    private const int FullyInstalledFlag = 4;

    public string? SteamFolder { get; } = steamFolder;

    public static SteamLibrary Detect()
    {
        var candidates = new[]
        {
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string,
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string,
        };
        return new SteamLibrary(candidates.Where(c => !string.IsNullOrEmpty(c)).Select(c => Path.GetFullPath(c!)).FirstOrDefault(Directory.Exists));
    }

    public InstalledGame? Find(uint appId) =>
        Libraries().Select(library => ReadManifest(library, appId)).FirstOrDefault(game => game is not null);

    /// <summary>Para quando a pessoa aponta a pasta. Aceita jogo fora da Steam, só que sem saber a versão.</summary>
    public static InstalledGame FromFolder(string folder, uint appId)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var common = Path.GetDirectoryName(full);
        var steamApps = common is null ? null : Path.GetDirectoryName(common);
        var library = steamApps is null ? null : Path.GetDirectoryName(steamApps);
        var known = library is null ? null : ReadManifest(library, appId);
        return known is not null && known.Folder.Equals(full, StringComparison.OrdinalIgnoreCase) ? known : new InstalledGame(appId, full, null, true);
    }

    private IEnumerable<string> Libraries()
    {
        if (SteamFolder is null) yield break;
        yield return SteamFolder;
        foreach (var library in ReadVdf(Path.Combine(SteamFolder, "steamapps", "libraryfolders.vdf"))?["libraryfolders"]?.Children.Values ?? [])
            if (library["path"]?.Value is { Length: > 0 } path && Path.IsPathFullyQualified(path)) yield return path;
    }

    private static InstalledGame? ReadManifest(string library, uint appId)
    {
        var state = ReadVdf(Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf"))?["AppState"];
        if (state?["installdir"]?.Value is not { } name) return null;
        try
        {
            var folder = Path.GetFullPath(Path.Combine(library, "steamapps", "common", SafeRelativePath.Parse(name).Value));
            if (!Directory.Exists(folder)) return null;
            var complete = int.TryParse(state["StateFlags"]?.Value, out var flags) && flags == FullyInstalledFlag;
            return new InstalledGame(appId, folder, state["buildid"]?.Value, complete);
        }
        catch (UnsafePathException)
        {
            return null;
        }
    }

    private static VdfNode? ReadVdf(string path)
    {
        try
        {
            return File.Exists(path) ? VdfNode.Parse(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            // Uma biblioteca ilegível (disco removido, arquivo cortado) não pode esconder as outras.
            return null;
        }
    }
}
