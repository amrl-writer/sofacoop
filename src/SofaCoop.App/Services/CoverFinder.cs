namespace SofaCoop.App.Services;

/// <summary>Usa a capa que a Steam já baixou. O projeto não distribui imagem de jogo.</summary>
public static class CoverFinder
{
    public static string? Find(string? steamFolder, uint appId)
    {
        if (steamFolder is null) return null;
        var cache = Path.Combine(steamFolder, "appcache", "librarycache");
        var old = Path.Combine(cache, $"{appId}_library_600x900.jpg");
        if (File.Exists(old)) return old;
        var folder = Path.Combine(cache, $"{appId}");
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "library_*.jpg", SearchOption.AllDirectories)
                .FirstOrDefault(f => Path.GetFileName(f) is "library_600x900.jpg" or "library_capsule.jpg")
            : null;
    }
}
