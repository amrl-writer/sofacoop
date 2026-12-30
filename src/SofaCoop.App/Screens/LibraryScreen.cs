using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Games;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

/// <param name="Seats">Um número por jogador, para as bolinhas coloridas. Vazio quando não sabemos quantos cabem.</param>
/// <param name="Last">O jogo que a pessoa acabou de abrir, para o foco voltar para ele.</param>
public sealed record GameCard(string Name, string Status, string View, string? Players, IReadOnlyList<int> Seats, bool Ready, GameArt Art, ICommand Open, bool Last)
{
    public override string ToString() => Name;
}

/// <summary>Tela inicial: uma fileira de capas por lista, com a arte do jogo escolhido ao fundo.</summary>
public sealed class LibraryScreen : Screen
{
    private const int MaxCards = 30;
    private readonly List<Func<List<GameCard>>> _lists = [];
    private readonly GameCatalog _catalog;

    public LibraryScreen(Shell shell, bool recovered) : base(shell)
    {
        Notice = recovered ? Texts.LibraryRecovered : null;
        _catalog = shell.Service.Games;
        // Primeiro o que está pronto, depois o que falta instalar; o que nem o jogo tem fica no fim.
        var recipes = shell.Service.Recipes.Select(shell.Service.GetStatus).OrderBy(s => Rank(shell, s)).ToList();
        List<FilterOption> tabs = [];
        void Add(string text, bool any, Func<List<GameCard>> list)
        {
            if (!any) return;
            var index = _lists.Count;
            _lists.Add(list);
            tabs.Add(new FilterOption(text, default, new ActionCommand(shell, () => SwitchTo(index))));
        }

        void AddCatalog(string text, bool owned)
        {
            var items = _catalog.LocalGames(owned, MaxCards);
            Add(text, items.Count > 0, () => items.Select(FromCatalog).ToList());
        }

        var mods = recipes.Where(s => s.Recipe.Mode != CoopMode.Standalone).ToList();
        var programs = recipes.Where(s => s.Recipe.Mode == CoopMode.Standalone).ToList();
        Add(Texts.TabCoop, mods.Count > 0, () => mods.Select(FromRecipe).ToList());
        AddCatalog(Texts.TabOwned, owned: true);
        AddCatalog(Texts.TabPopular, owned: false);
        Add(Texts.TabPrograms, programs.Count > 0, () => programs.Select(FromRecipe).ToList());
        Tabs = tabs;
        Search = new ActionCommand(shell, shell.OpenSearch);
        Settings = new ActionCommand(shell, () => shell.Go(new SettingsScreen(shell)));
        Show(Math.Clamp(shell.LastTab, 0, tabs.Count - 1));
    }

    public override string Title => "";

    public override bool IsHome => true;

    public override bool HasTabs => true;

    public string? Notice { get; }

    public IReadOnlyList<FilterOption> Tabs { get; }

    public IReadOnlyList<GameCard> Games { get; private set; } = [];

    /// <summary>O jogo com o foco. O último continua na tela enquanto o foco está nas abas.</summary>
    public GameCard? Chosen { get; private set; }

    public ICommand Search { get; }

    public ICommand Settings { get; }

    // B não fecha o programa: seria fácil sair sem querer.
    public override bool CanGoBack => false;

    public override void Back() { }

    public override void OnFocus(object? item)
    {
        if (item is not GameCard card || card == Chosen) return;
        Chosen = card;
        Changed(nameof(Chosen));
        SetBackdrop(card.Art);
    }

    public override void SwitchTab(int step) => SwitchTo((Shell.LastTab + step + Tabs.Count) % Tabs.Count);

    private void SwitchTo(int index)
    {
        Shell.LastCard = null;
        Show(index);
        Shell.RequestFocus("shelf");
    }

    private void Show(int index)
    {
        Shell.LastTab = index;
        for (var i = 0; i < Tabs.Count; i++) Tabs[i].Selected = i == index;
        Games = _lists[index]();
        Changed(nameof(Games));
        OnFocus(Games.FirstOrDefault(g => g.Last) ?? Games[0]);
    }

    private GameCard FromRecipe(GameStatus status)
    {
        var recipe = status.Recipe;
        return Card(recipe.Id, recipe.Game.Name, Describe(status), Texts.Screen(recipe.PlayersSee), recipe.Players, status.Installed is not null,
            new GameArt(Shell.Service.Covers, recipe.Game.Name, recipe.Game.SteamAppId, _catalog.Entry(recipe.Game.SteamAppId), recipe.Category, Leaving), () => new GameScreen(Shell, recipe));
    }

    private GameCard FromCatalog(CatalogItem item)
    {
        var installed = Shell.Service.IsInSteam(item.AppId);
        var view = item.Entry!.Has(GameTraits.Split) ? Texts.ScreenSplit : item.Entry.Has(GameTraits.Together) ? Texts.ScreenTogether : Texts.ScreenUnknown;
        return Card($"steam-{item.AppId}", item.Name, installed ? Texts.TagInstalled : Texts.StatusNative, view, null, installed,
            new GameArt(Shell.Service.Covers, item.Name, item.AppId, item.Entry, cancellation: Leaving), () => new GameInfoScreen(Shell, item));
    }

    private GameCard Card(string id, string name, string status, string view, PlayerRange? players, bool ready, GameArt art, Func<Screen> open) =>
        new(name, status, view, players is null ? null : Texts.PlayerCount(players), players is null ? [] : Enumerable.Range(0, players.Max).ToList(), ready, art, new ActionCommand(Shell, () =>
        {
            Shell.LastCard = id;
            Shell.Go(open());
        }), id == Shell.LastCard);

    private static int Rank(Shell shell, GameStatus status) =>
        status.Recipe.Status == RecipeStatus.Broken ? 5
        : status.Installed is not null ? 0
        : status.Recipe.Mode == CoopMode.Standalone ? 3
        : status.Game is null ? shell.Service.IsKnown(status.Recipe.Game.SteamAppId) ? 2 : 4
        : 1;

    private static string Describe(GameStatus status) =>
        status.Recipe.Status == RecipeStatus.Broken ? Texts.StatusBlocked
        : status.Game is null ? Texts.StatusGameMissing
        : status.Recipe.Category is { } category ? Texts.Category(category) + (status.Installed is null ? "" : Texts.InstalledSuffix)
        : status.Installed is null ? Texts.StatusNotInstalled
        : Texts.StatusReady;
}
