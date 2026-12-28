using System.Windows.Input;
using Avalonia.Media.Imaging;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

public sealed record GameCard(string Name, string Status, bool Ready, Bitmap? Cover, ICommand Open);

public sealed class LibraryScreen : Screen
{
    public LibraryScreen(Shell shell, bool recovered) : base(shell)
    {
        Notice = recovered ? Texts.LibraryRecovered : null;
        Games = shell.Service.Recipes.Select(recipe =>
        {
            var status = shell.Service.GetStatus(recipe);
            return new GameCard(recipe.Game.Name, Describe(status), status.Installed is not null, LoadCover(shell, recipe),
                new ActionCommand(shell, () => shell.Go(new GameScreen(shell, recipe))));
        }).ToList();
        Settings = new ActionCommand(shell, () => shell.Go(new SettingsScreen(shell)));
    }

    public override string Title => Texts.LibraryTitle;

    public string? Notice { get; }

    public IReadOnlyList<GameCard> Games { get; }

    public ICommand Settings { get; }

    // B não fecha o programa: seria fácil sair sem querer.
    public override bool CanGoBack => false;

    public override void Back() { }

    internal static Bitmap? LoadCover(Shell shell, Recipe recipe)
    {
        if (CoverFinder.Find(shell.Service.SteamFolder, recipe.Game.SteamAppId) is not { } path) return null;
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

    private static string Describe(GameStatus status) =>
        status.Recipe.Status == RecipeStatus.Broken ? Texts.StatusBlocked
        : status.Game is null ? Texts.StatusGameMissing
        : status.Installed is null ? Texts.StatusNotInstalled
        : Texts.StatusReady;
}
