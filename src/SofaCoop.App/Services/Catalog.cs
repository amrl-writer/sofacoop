using SofaCoop.Core.Games;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Services;

/// <summary>Receitas embutidas no executável (ADR 0006).</summary>
public static class Catalog
{
    /// <summary>Lista de jogos da Steam (ADR 0008).</summary>
    public static IReadOnlyList<GameEntry> LoadGames()
    {
        using var reader = new StreamReader(typeof(Catalog).Assembly.GetManifestResourceStream("games.tsv")!);
        return GameList.Read(reader);
    }

    public static IReadOnlyList<Recipe> Load()
    {
        var assembly = typeof(Catalog).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("recipes/", StringComparison.Ordinal))
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                return RecipeReader.Read(copy.ToArray());
            })
            .OrderBy(r => r.Status == RecipeStatus.Broken)
            .ThenBy(r => r.Game.Name, StringComparer.CurrentCulture)
            .ToList();
    }
}
