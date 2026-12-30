using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.JoyCons;
using SofaCoop.Platform.Steam;
using SofaCoop.Sources;

namespace SofaCoop.App.Screens;

/// <summary>Sempre diz o que aconteceu e o que fazer em seguida.</summary>
public sealed class ErrorScreen : Screen
{
    private readonly Screen _from;

    public ErrorScreen(Shell shell, Exception error, Screen from, Action retry) : base(shell)
    {
        _from = from;
        (What, Next) = Explain(error);
        Retry = new ActionCommand(shell, () =>
        {
            // Sai do erro antes de repetir: se falhar de novo, B volta para a tela de origem, não para este erro.
            Back();
            retry();
        });
        Leave = new ActionCommand(shell, Back);
        Copy = new ActionCommand(shell, async () =>
        {
            await shell.CopyText(shell.Service.BuildDiagnostics(shell.Pads.Count));
            Copied = Texts.Copied;
            Changed(nameof(Copied));
        });
    }

    public override string Title => Texts.ErrorTitle;

    public string What { get; }

    public string Next { get; }

    public string? Copied { get; private set; }

    public ICommand Retry { get; }

    public ICommand Leave { get; }

    public ICommand Copy { get; }

    public override void Back() => Shell.Go(_from);

    internal static (string What, string Next) Explain(Exception error)
    {
        var (kind, detail) = error switch
        {
            InstallException e => (e.Failure.ToString(), null),
            DownloadException e => (e.Failure.ToString(), null),
            DriverException e => (e.Failure.ToString(), null),
            LaunchException e => (e.Failure.ToString(), null),
            PlanException e => (e.Problems[0].Kind.ToString(), e.Problems[0].Kind == PlanProblemKind.ConflictingFile ? e.Problems[0].Detail : e.Problems[0].Path.ToString()),
            ManualDownloadException => ("ManualDownload", null),
            GameNotReadyException => ("GameNotReady", null),
            HashMismatchException => (nameof(DownloadFailure.HashMismatch), null),
            UnsafeArchiveException or UnsafePathException or InvalidDataException => (nameof(InstallFailure.PackageCorrupt), null),
            UnsafeLinkException => (nameof(InstallFailure.UnsafeLink), null),
            UnauthorizedAccessException => (nameof(InstallFailure.NoPermission), null),
            IOException => (nameof(InstallFailure.DiskError), null),
            _ => ("Unexpected", (string?)null),
        };
        var (what, next) = Texts.Error(kind);
        return (Texts.Format(what, detail ?? ""), Texts.Format(next, detail ?? ""));
    }
}
