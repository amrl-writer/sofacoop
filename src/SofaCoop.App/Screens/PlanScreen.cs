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
            // No Nexus, a referência é só número.
            var name = p.Source == PackageSource.Nexus ? p.Id.Replace('-', ' ') : p.Ref.Split('/')[1].Replace('_', ' ');
            return new PlannedDownload(name, Texts.Format(Texts.PlanBy, p.Author, host), FormatSize(p.SizeBytes));
        }).ToList();
        var install = Texts.Format(Texts.PlanInstall, status.Game!.Folder);
        Steps = status.Recipe.Mode == CoopMode.Standalone ? [install, Texts.PlanRemove] : status.Recipe.Launch.Copies is not null ? [Texts.PlanCopies, Texts.PlanCopiesSaves, Texts.PlanCopiesUndo] : [Texts.PlanBackup, install, Texts.PlanUndo];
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
        if (await Task.Run(() => Shell.Service.FindManual(_status.Recipe)) is { } manual)
        {
            Shell.Go(new ManualDownloadScreen(Shell, _status, manual, this, InstallAsync));
            return;
        }

        using var cancel = new CancellationTokenSource();
        var screen = new ProgressScreen(Shell, Texts.ProgressDownloading, cancel);
        Shell.Go(screen);
        await Shell.Service.InstallAsync(_status, new Progress<InstallProgress>(screen.Report), cancel.Token);
        var installed = Shell.Service.GetStatus(_status.Recipe);
        Shell.Go(new GameScreen(Shell, _status.Recipe, Texts.InstalledNow));
        // A partir da tela do jogo: se o teste não abrir, tentar de novo repete o teste, não a instalação.
        if (Shell.Service.NeedsSelfTest(installed)) SelfTestRun.Start(Shell, installed);
    }

    private static string FormatSize(long bytes) =>
        bytes < 1024 * 1024 ? $"{Math.Max(1, bytes / 1024)} KB" : $"{bytes / 1024.0 / 1024.0:0.#} MB";
}
