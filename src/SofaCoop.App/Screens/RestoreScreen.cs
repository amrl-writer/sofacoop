using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Install;

namespace SofaCoop.App.Screens;

/// <summary>Só aparece quando há arquivo alterado. Nada é apagado em silêncio.</summary>
public sealed class RestoreScreen : Screen
{
    private const int MaxShown = 7;
    private readonly GameStatus _status;

    public RestoreScreen(Shell shell, GameStatus status, IReadOnlyList<string> changes) : base(shell)
    {
        _status = status;
        Files = changes.Count <= MaxShown ? changes : [.. changes.Take(MaxShown - 1), Texts.Format(Texts.MoreFiles, changes.Count - MaxShown + 1)];
        SetAside = new ActionCommand(shell, () => RunAsync(shell, status, RestoreMode.SetAsideChanged));
        Keep = new ActionCommand(shell, () => RunAsync(shell, status, RestoreMode.KeepChanged));
        Cancel = new ActionCommand(shell, Back);
    }

    public override string Title => Texts.RestoreTitle;

    public IReadOnlyList<string> Files { get; }

    public ICommand SetAside { get; }

    public ICommand Keep { get; }

    public ICommand Cancel { get; }

    public override void Back() => Shell.Go(new GameScreen(Shell, _status.Recipe));

    internal static async Task RunAsync(Shell shell, GameStatus status, RestoreMode mode)
    {
        shell.Go(new ProgressScreen(shell, Texts.ProgressRestoring, null));
        var report = await shell.Service.RestoreAsync(status, mode);
        var notice = report.Kept.Count > 0 ? Texts.Format(Texts.RestoredKept, report.Kept.Count)
            : report.SetAside.Count > 0 ? Texts.Format(Texts.RestoredAside, report.SetAside.Count)
            : status.Recipe.Mode == CoopMode.Standalone ? Texts.ProgramRemoved
            : Texts.RestoredClean;
        shell.Go(new GameScreen(shell, status.Recipe, notice));
    }
}
