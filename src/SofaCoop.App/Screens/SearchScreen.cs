using System.ComponentModel;
using System.Globalization;
using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Games;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

public sealed record KeyCap(string Text, ICommand Press, bool Start);

/// <param name="Last">O jogo que a pessoa acabou de abrir, para o foco voltar para ele.</param>
public sealed record SearchResult(string Name, string Tag, bool Ready, GameArt Art, ICommand Open, bool Last)
{
    public override string ToString() => Name;
}

public sealed class FilterOption(string text, CatalogFilter filter, ICommand choose) : INotifyPropertyChanged
{
    private bool _selected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Text { get; } = text;

    public CatalogFilter Filter { get; } = filter;

    public ICommand Choose { get; } = choose;

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
        }
    }
}

/// <summary>Busca no catálogo inteiro. Funciona com o teclado do computador ou com o da tela.</summary>
public sealed class SearchScreen : Screen
{
    private const int MaxResults = 40;
    private const int MaxQuery = 40;
    private CatalogFilter _filter;
    private CancellationTokenSource _images = new();
    private uint _lastOpened;
    private string? _lastRecipe;

    public SearchScreen(Shell shell) : base(shell)
    {
        Keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"
            .Select(c => new KeyCap(c.ToString(), new ActionCommand(shell, () => Type(c.ToString())), c == 'A')).ToList();
        Space = new ActionCommand(shell, () => Type(" "));
        EraseOne = new ActionCommand(shell, () => Erase());
        Filters = new (string Text, CatalogFilter Filter)[]
        {
            (Texts.FilterAll, CatalogFilter.All), (Texts.FilterReady, CatalogFilter.Ready), (Texts.FilterOwned, CatalogFilter.Owned),
            (Texts.FilterSameScreen, CatalogFilter.SameScreen), (Texts.ScreenSplit, CatalogFilter.Split), (Texts.ScreenTogether, CatalogFilter.Together), (Texts.FilterFree, CatalogFilter.Free),
            (Texts.FilterRecomps, CatalogFilter.Recomps), (Texts.FilterEmulators, CatalogFilter.Emulators),
        }.Select(f => new FilterOption(f.Text, f.Filter, new ActionCommand(shell, () => Select(f.Filter)))).ToList();
        Select(CatalogFilter.All);
    }

    public override string Title => Texts.SearchTitle;

    public string Query { get; private set; } = "";

    public string Shown => Query.Length == 0 ? Texts.SearchHint : Query;

    public bool IsEmpty => Query.Length == 0;

    public string Count { get; private set; } = "";

    public IReadOnlyList<KeyCap> Keys { get; }

    public ICommand Space { get; }

    public ICommand EraseOne { get; }

    public IReadOnlyList<FilterOption> Filters { get; }

    public IReadOnlyList<SearchResult> Results { get; private set; } = [];

    public override bool HasTabs => true;

    public override void Back() => Shell.LeaveSearch();

    public override void SwitchTab(int step)
    {
        var index = Filters.TakeWhile(f => !f.Selected).Count();
        Select(Filters[(index + step + Filters.Count) % Filters.Count].Filter);
        Shell.RequestFocus("poster");
    }

    public void Type(string text)
    {
        if (Query.Length + text.Length > MaxQuery || (Query.Length == 0 && string.IsNullOrWhiteSpace(text))) return;
        Query += text.ToLower(CultureInfo.CurrentCulture);
        Refresh();
    }

    /// <returns>Falso quando não havia o que apagar.</returns>
    public bool Erase()
    {
        if (Query.Length == 0) return false;
        Query = Query[..^1];
        Refresh();
        return true;
    }

    /// <summary>Atualiza a lista. Também ao voltar de um jogo, que pode ter acabado de ser instalado.</summary>
    public void Refresh()
    {
        var (best, total) = Shell.Service.Games.Find(Query, _filter, MaxResults);
        // As capas da busca anterior que ainda não chegaram já não interessam.
        _images.Cancel();
        _images = CancellationTokenSource.CreateLinkedTokenSource(Leaving);
        Results = best.Select(ToResult).ToList();
        Count = total == 0 ? Texts.SearchNothing : Texts.Format(Texts.SearchCount, total);
        foreach (var name in new[] { nameof(Results), nameof(Count), nameof(Shown), nameof(IsEmpty) }) Changed(name);
    }

    private void Select(CatalogFilter filter)
    {
        _filter = filter;
        foreach (var option in Filters) option.Selected = option.Filter == filter;
        Refresh();
    }

    private SearchResult ToResult(CatalogItem item)
    {
        var tag = item.Recipe is { } recipe
            ? recipe.Status == RecipeStatus.Broken ? Texts.StatusBlocked : Texts.Screen(recipe.PlayersSee)
            : item.Entry!.Has(GameTraits.Split) ? Texts.ScreenSplit
            : item.Entry.Has(GameTraits.Together) ? Texts.ScreenTogether
            : item.Entry.Has(GameTraits.Local) ? Texts.TagSameScreen
            : item.Entry.Has(GameTraits.OnlineCoop) ? Texts.TagOnlineOnly : item.Entry.Has(GameTraits.Multiplayer) ? Texts.TagOnline : Texts.TagSolo;
        var last = item.Recipe is null ? _lastRecipe is null && item.AppId == _lastOpened : item.Recipe.Id == _lastRecipe;
        return new SearchResult(item.Name, tag, item.Recipe is { Status: not RecipeStatus.Broken },
            new GameArt(Shell.Service.Covers, item.Name, item.AppId, item.Entry, item.Recipe?.Category, _images.Token), new ActionCommand(Shell, () =>
        {
            (_lastOpened, _lastRecipe) = (item.AppId, item.Recipe?.Id);
            Shell.Go(item.Recipe is null ? new GameInfoScreen(Shell, item) : new GameScreen(Shell, item.Recipe));
        }), last);
    }
}
