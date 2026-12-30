using SofaCoop.Core.Games;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Services;

/// <param name="Recipe">Nula quando o launcher não instala nada neste jogo.</param>
/// <param name="Entry">Nula em programa avulso e em jogo que não está na lista da Steam.</param>
/// <param name="Owned">A Steam deste computador conhece o jogo.</param>
public sealed record CatalogItem(string Name, uint AppId, Recipe? Recipe, GameEntry? Entry, bool Owned);

public enum CatalogFilter
{
    All,
    Ready,
    Owned,
    SameScreen,
    Split,
    Together,
    Free,
    Recomps,
    Emulators,
}

/// <summary>Junta as receitas com a lista da Steam e busca nas duas.</summary>
public sealed class GameCatalog
{
    private readonly GameSearch<CatalogItem> _search;
    private readonly Dictionary<uint, GameEntry> _byId;

    public GameCatalog(IReadOnlyList<Recipe> recipes, IReadOnlyList<GameEntry> games, IReadOnlySet<uint> owned)
    {
        var byId = _byId = games.ToDictionary(g => g.AppId);
        var items = recipes.Select(r => new CatalogItem(r.Game.Name, r.Game.SteamAppId, r, byId.GetValueOrDefault(r.Game.SteamAppId), owned.Contains(r.Game.SteamAppId))).ToList();
        var covered = recipes.Select(r => r.Game.SteamAppId).ToHashSet();
        items.AddRange(games.Where(g => !covered.Contains(g.AppId)).Select(g => new CatalogItem(g.Name, g.AppId, null, g, owned.Contains(g.AppId))));
        // Primeiro o que o launcher resolve sozinho, depois o que a pessoa já tem, depois o mais conhecido.
        _search = new GameSearch<CatalogItem>(items, i => i.Name, i => (i.Recipe is null ? 0 : 1e10) + (i.Owned ? 1e9 : 0) + Fame(i.Entry));
    }

    /// <summary>O que a lista da Steam diz do jogo. Nulo se ele não está nela.</summary>
    public GameEntry? Entry(uint appId) => _byId.GetValueOrDefault(appId);

    public (IReadOnlyList<CatalogItem> Best, int Total) Find(string query, CatalogFilter filter, int limit) => _search.Find(query, limit, filter switch
    {
        CatalogFilter.Ready => i => i.Recipe is { Status: not RecipeStatus.Broken },
        CatalogFilter.Owned => i => i.Owned,
        CatalogFilter.SameScreen => i => i.Recipe is not null || i.Entry!.Has(GameTraits.Local),
        CatalogFilter.Split => i => i.Recipe is { } r ? r.PlayersSee is ScreenKind.Split or ScreenKind.Windows : i.Entry!.Has(GameTraits.Split),
        CatalogFilter.Together => i => i.Recipe is { } r ? r.PlayersSee == ScreenKind.Together : i.Entry!.Has(GameTraits.Together),
        CatalogFilter.Free => i => i.Recipe?.Category == RecipeCategory.Free || i.Entry?.Has(GameTraits.Free) == true,
        CatalogFilter.Recomps => i => i.Recipe?.Category == RecipeCategory.Recomp,
        CatalogFilter.Emulators => i => i.Recipe?.Category == RecipeCategory.Emulator,
        _ => null,
    });

    /// <summary>Os mais conhecidos que já vêm com modo na mesma TV, sem contar os que têm receita.</summary>
    public IReadOnlyList<CatalogItem> LocalGames(bool owned, int limit) =>
        _search.Find("", limit, i => i.Recipe is null && i.Owned == owned && i.Entry!.Has(GameTraits.Local)).Best;

    /// <summary>Entre dois parecidos em fama, vem antes o que dá para jogar junto.</summary>
    private static double Fame(GameEntry? entry) => entry is null ? 0 : (double)entry.Reviews * (entry.Has(GameTraits.Local) ? 3 : entry.Has(GameTraits.OnlineCoop) ? 2 : 1);
}
