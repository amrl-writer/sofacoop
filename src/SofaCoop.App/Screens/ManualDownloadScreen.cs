using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Screens;

/// <summary>
/// O Nexus só entrega o arquivo a quem clica no site. O launcher abre a página, espera o arquivo aparecer nos
/// downloads da pessoa, reconhece pelo conteúdo e continua sozinho.
/// </summary>
public sealed class ManualDownloadScreen : Screen
{
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1.5);
    private readonly GameStatus _status;

    public ManualDownloadScreen(Shell shell, GameStatus status, RecipePackage package, Func<Task> then) : base(shell)
    {
        _status = status;
        Mod = Texts.Format(Texts.ManualWhy, package.Author);
        var open = new ActionCommand(shell, () => PackageReference.TryParse(package.Source, package.Ref, out var reference) ? shell.OpenPage(reference.PageUri) : Task.CompletedTask);
        Actions = [new(Texts.ManualOpen, open, true), new(Texts.GoBack, new ActionCommand(shell, Back), false)];
        // Erro na instalação vira tela de erro, como em qualquer botão.
        new ActionCommand(shell, () => WaitAsync(then)).Execute(null);
    }

    public override string Title => Texts.ManualTitle;

    public string Mod { get; }

    public IReadOnlyList<string> Steps { get; } = [Texts.ManualStep1, Texts.ManualStep2, Texts.ManualStep3];

    public IReadOnlyList<ScreenAction> Actions { get; }

    public override void Back() => Shell.Go(new GameScreen(Shell, _status.Recipe));

    private async Task WaitAsync(Func<Task> then)
    {
        while (!Leaving.IsCancellationRequested)
        {
            if (await Task.Run(() => Shell.Service.FindManual(_status.Recipe)) is null)
            {
                if (Leaving.IsCancellationRequested) return;
                Shell.Restore();
                await then();
                return;
            }

            await Task.WhenAny(Task.Delay(Pace, Leaving));
        }
    }
}
