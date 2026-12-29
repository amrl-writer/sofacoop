using SofaCoop.App.Localization;
using SofaCoop.App.Services;

namespace SofaCoop.App.Screens;

public sealed class ProgressScreen(Shell shell, string title, CancellationTokenSource? cancel, string? hint = null) : Screen(shell)
{
    private string _title = title;
    private bool _canCancel = cancel is not null;

    public override string Title => _title;

    public double Fraction { get; private set; }

    public bool Indeterminate => cancel is null;

    public string Hint => _canCancel ? Texts.ProgressCanCancel : hint ?? Texts.ProgressDontClose;

    public override bool CanGoBack => _canCancel;

    /// <summary>Só o download pode ser cancelado. Uma instalação começada termina ou se desfaz sozinha.</summary>
    public override void Back()
    {
        if (_canCancel) cancel!.Cancel();
    }

    public void Report(InstallProgress progress)
    {
        Fraction = progress.Fraction;
        _canCancel = progress.Stage == InstallStage.Downloading;
        _title = _canCancel ? Texts.ProgressDownloading : Texts.ProgressInstalling;
        Changed(nameof(Fraction));
        Changed(nameof(Title));
        Changed(nameof(Hint));
        Changed(nameof(CanGoBack));
    }
}
