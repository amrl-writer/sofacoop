using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

public sealed record FolderEntry(string Name, ICommand Open, bool Primary);

/// <summary>Escolha de pasta própria: a janela do Windows não funciona com controle.</summary>
public sealed class FolderScreen : Screen
{
    private readonly Recipe _recipe;
    private readonly string? _folder;

    public FolderScreen(Shell shell, Recipe recipe, string? folder = null) : base(shell)
    {
        _recipe = recipe;
        _folder = folder;
        Location = folder ?? Texts.FolderDrives;
        Hint = Texts.Format(Texts.FolderHint, recipe.Game.Executable);
        Entries = Build().ToList();
    }

    public override string Title => Texts.Format(Texts.FolderTitle, _recipe.Game.Name);

    public string Location { get; }

    public string Hint { get; }

    public IReadOnlyList<FolderEntry> Entries { get; }

    public override void Back()
    {
        if (_folder is null) Shell.Go(new GameScreen(Shell, _recipe));
        else Shell.Go(new FolderScreen(Shell, _recipe, Path.GetDirectoryName(_folder)));
    }

    private IEnumerable<FolderEntry> Build()
    {
        FolderEntry To(string name, string path) => new(name, new ActionCommand(Shell, () => Shell.Go(new FolderScreen(Shell, _recipe, path))), false);
        if (_folder is null)
        {
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady)) yield return To(drive.Name, drive.Name);
            yield break;
        }

        if (File.Exists(Path.Combine(_folder, _recipe.Game.Executable.Value)))
            yield return new FolderEntry(Texts.FolderUse, new ActionCommand(Shell, Choose), true);
        yield return new FolderEntry(Texts.FolderUp, new ActionCommand(Shell, Back), false);
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
        foreach (var child in Directory.EnumerateDirectories(_folder, "*", options).Order(StringComparer.CurrentCultureIgnoreCase))
            yield return To(Path.GetFileName(child), child);
    }

    private void Choose()
    {
        Shell.Service.Settings.GameFolders[_recipe.Game.SteamAppId] = _folder!;
        Shell.Service.SaveSettings();
        Shell.Go(new GameScreen(Shell, _recipe));
    }
}
