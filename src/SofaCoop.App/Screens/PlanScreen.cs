using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

public sealed record PlannedDownload(string Name, string Origin, string Size);

/// <summary>Mostra o que será baixado, de onde e de quem, antes de começar.</summary>
public sealed class PlanScreen : Screen
{
    private readonly GameStatus _status;

    public PlanScreen(Shell shell, GameStatus status) : base(shell)
    {
        _status = status;
        Downloads = status.Recipe.Packages.Select(p =>
        {
            var host = PackageReference.TryParse(p.Source, p.Ref, out var reference) ? reference.PageUri.Host : p.Source.ToString();
            return new PlannedDownload(p.Ref.Split('/')[1].Replace('_', ' '), Texts.Format(Texts.PlanBy, p.Author, host), FormatSize(p.SizeBytes));
        }).ToList();
        var install = Texts.Format(Texts.PlanInstall, status.Game!.Folder);
        Steps = status.Recipe.Mode == CoopMode.Standalone ? [install, Texts.PlanRemove] : [Texts.PlanBackup, install, Texts.PlanUndo];
        Start = new ActionCommand(shell, InstallAsync);
        Cancel = new ActionCommand(shell, Back);
    }

    public override string Title => Texts.PlanTitle;

    public IReadOnlyList<PlannedDownload> Downloads { get; }

    public IReadOnlyList<string> Steps { get; }

    public ICommand Start { get; }

    public ICommand Cancel { get; }

    public override void Back() => Shell.Go(new GameScreen(Shell, _status.Recipe));

    private async Task InstallAsync()
    {
        using var cancel = new CancellationTokenSource();
        var screen = new ProgressScreen(Shell, Texts.ProgressDownloading, cancel);
        Shell.Go(screen);
        await Shell.Service.InstallAsync(_status, new Progress<InstallProgress>(screen.Report), cancel.Token);
        Shell.Go(new GameScreen(Shell, _status.Recipe, Texts.InstalledNow));
    }

    private static string FormatSize(long bytes) =>
        bytes < 1024 * 1024 ? $"{Math.Max(1, bytes / 1024)} KB" : $"{bytes / 1024.0 / 1024.0:0.#} MB";
}
