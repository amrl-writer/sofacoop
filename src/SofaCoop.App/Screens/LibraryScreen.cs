using System.Windows.Input;
using Avalonia.Media.Imaging;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

public sealed record GameCard(string Name, string Status, string View, bool Ready, Bitmap? Cover, ICommand Open);

public sealed class LibraryScreen : Screen
{
    public LibraryScreen(Shell shell, bool recovered) : base(shell)
    {
        Notice = recovered ? Texts.LibraryRecovered : null;
        // Primeiro o que está pronto, depois o que falta instalar; o que nem o jogo tem fica no fim.
        Games = shell.Service.Recipes.Select(shell.Service.GetStatus).OrderBy(s => Rank(shell, s)).Select(status =>
        {
            var recipe = status.Recipe;
            return new GameCard(recipe.Game.Name, Describe(status), Texts.Screen(recipe.PlayersSee), status.Installed is not null, LoadCover(shell, recipe.Game.SteamAppId),
                new ActionCommand(shell, () => shell.Go(new GameScreen(shell, recipe))));
        }).ToList();
        Search = new ActionCommand(shell, shell.OpenSearch);
        Settings = new ActionCommand(shell, () => shell.Go(new SettingsScreen(shell)));
    }

    public override string Title => Texts.LibraryTitle;

    public string? Notice { get; }

    public IReadOnlyList<GameCard> Games { get; }

    public ICommand Search { get; }

    public ICommand Settings { get; }

    // B não fecha o programa: seria fácil sair sem querer.
    public override bool CanGoBack => false;

    public override void Back() { }

    internal static Bitmap? LoadCover(Shell shell, uint appId)
    {
        if (CoverFinder.Find(shell.Service.SteamFolder, appId) is not { } path) return null;
        try
        {
            using var stream = File.OpenRead(path);
            return Bitmap.DecodeToWidth(stream, 600);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            shell.Service.Log.Write($"capa ilegível: {ex.Message}");
            return null;
        }
    }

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
