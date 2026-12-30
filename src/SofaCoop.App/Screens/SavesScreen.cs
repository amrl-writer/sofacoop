using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Platform.Install;

namespace SofaCoop.App.Screens;

/// <summary>Escolher um save guardado e confirmar a troca.</summary>
public sealed class SavesScreen : Screen
{
    private const int PerPage = 5;
    private readonly Action _back;

    private SavesScreen(Shell shell, string explain, IReadOnlyList<ScreenAction> actions, Action back) : base(shell)
    {
        Explain = explain;
        _back = back;
        Actions = [.. actions, new ScreenAction(Texts.GoBack, new ActionCommand(shell, Back), actions.Count == 0)];
    }

    public override string Title => Texts.SavesTitle;

    public string Explain { get; }

    public IReadOnlyList<ScreenAction> Actions { get; }

    public override void Back() => _back();

    public static async Task OpenAsync(Shell shell, GameStatus status) => ShowPage(shell, status, await shell.Service.ListSavesAsync(status), 0);

    private static void ShowPage(Shell shell, GameStatus status, IReadOnlyList<SaveCopy> copies, int start)
    {
        List<ScreenAction> actions = [.. copies.Skip(start).Take(PerPage).Select((copy, i) => new ScreenAction(Describe(copy), new ActionCommand(shell, () => Confirm(shell, status, copies, start, copy)), i == 0))];
        if (start + PerPage < copies.Count) actions.Add(new ScreenAction(Texts.SavesOlder, new ActionCommand(shell, () => ShowPage(shell, status, copies, start + PerPage)), false));
        shell.Go(new SavesScreen(shell, copies.Count == 0 ? Texts.SavesNone : Texts.SavesExplain, actions, () =>
        {
            if (start == 0) shell.Go(new GameScreen(shell, status.Recipe));
            else ShowPage(shell, status, copies, start - PerPage);
        }));
    }

    private static void Confirm(Shell shell, GameStatus status, IReadOnlyList<SaveCopy> copies, int start, SaveCopy copy) =>
        shell.Go(new SavesScreen(shell, Texts.Format(Texts.SavesConfirm, Describe(copy)), [new ScreenAction(Texts.SavesUse, new ActionCommand(shell, async () =>
        {
            shell.Go(new ProgressScreen(shell, Texts.SavesProgress, null));
            await shell.Service.RestoreSaveAsync(status, copy);
            shell.Go(new GameScreen(shell, status.Recipe, Texts.SavesDone));
        }), true)], () => ShowPage(shell, status, copies, start)));

    private static string Describe(SaveCopy copy) => Texts.Format(copy.FromInstall ? Texts.SaveFromInstall : Texts.SaveFromMatch, copy.When.ToLocalTime());
}
