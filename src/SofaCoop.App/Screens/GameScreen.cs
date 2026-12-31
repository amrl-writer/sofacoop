using System.Windows.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.Steam;

namespace SofaCoop.App.Screens;

public sealed record ScreenAction(string Text, ICommand Command, bool Primary);

/// <summary>Um jogo, com uma ação principal conforme a situação dele.</summary>
public sealed class GameScreen : Screen
{
    private readonly GameStatus _status;
    private readonly PlayResult? _played;

    /// <summary>"Voltar" é sempre a última.</summary>
    private const int MaxActions = 4;

    /// <param name="played">Como terminou a partida que acabou de fechar.</param>
    /// <param name="trouble">O que deu errado antes de chegar aqui.</param>
    public GameScreen(Shell shell, Recipe recipe, string? notice = null, PlayResult? played = null, string? trouble = null) : base(shell)
    {
        _played = played;
        _status = shell.Service.GetStatus(recipe);
        Notice = notice ?? (played?.SavesReturned > 0 ? Texts.SaveReturned : null);
        Art = new GameArt(shell.Service.Covers, recipe.Game.Name, recipe.Game.SteamAppId, shell.Service.Games.Entry(recipe.Game.SteamAppId), recipe.Category, Leaving);
        SetBackdrop(Art);
        Players = Texts.PlayerCount(recipe.Players);
        Seats = Enumerable.Range(0, recipe.Players.Max).ToList();
        View = Texts.ScreenLong(recipe.PlayersSee);
        Warning = trouble ?? FindTrouble() ?? FindWarning();
        // Com tudo junto não cabe. Sai o que o B e o Esc já fazem.
        Actions = BuildActions().Take(MaxActions).ToList();
        Steps = _status.Installed is null ? [] : recipe.HowToPlay.Select((text, i) => $"{i + 1}. {text}").ToList();
    }

    public override string Title => _status.Recipe.Game.Name;

    public string? Notice { get; }

    public GameArt Art { get; }

    public IReadOnlyList<int> Seats { get; }

    public string Players { get; }

    /// <summary>Tela dividida, todos na mesma tela ou uma janela por pessoa.</summary>
    public string View { get; }

    public string? Warning { get; }

    public IReadOnlyList<ScreenAction> Actions { get; }

    public IReadOnlyList<string> Steps { get; }

    public bool HasSteps => Steps.Count > 0;

    private bool Standalone => _status.Recipe.Mode == CoopMode.Standalone;

    /// <summary>O que deu errado na partida que acabou de fechar. Programa avulso não tem mod, e fechar logo é normal.</summary>
    private string? FindTrouble() => _status.Installed is null ? null : _played switch
    {
        { End: PlayEnd.NeverOpened } when Standalone => Texts.PlayProgramNeverOpened,
        _ when Standalone => null,
        { End: PlayEnd.NeverOpened } => Texts.PlayNeverOpened,
        { OriginalChanged: true } => Texts.PlayOriginalChanged,
        { Mod: ModHealth.Broken } => Texts.PlayModBroken,
        { Mod: ModHealth.NotLoaded } => Texts.PlayModMissing,
        { End: PlayEnd.ClosedEarly } => Texts.PlayClosedEarly,
        _ => null,
    };

    private string? FindWarning() =>
        _status.Recipe.Status == RecipeStatus.Broken ? _status.Recipe.StatusReason
        : _status.Game is null ? Texts.GameMissingHint
        : _status.Build == BuildCompatibility.Changed ? Texts.BuildChangedHint
        : Standalone ? Texts.StandaloneHint
        : _status.Installed is not null && Shell.Service.FindSelfTest(_status) is { } tested ? tested == SelfTestEnd.Passed ? _status.Recipe.Status == RecipeStatus.Experimental ? Texts.ExperimentalTested : null : Texts.SelfTestUnclear
        : _status.Recipe.Status == RecipeStatus.Experimental ? Texts.ExperimentalHint
        : null;

    private IEnumerable<ScreenAction> BuildActions()
    {
        var recipe = _status.Recipe;
        ScreenAction Action(string text, Action run, bool primary = false) => new(text, new ActionCommand(Shell, run), primary);
        var pickFolder = () => Shell.Go(new FolderScreen(Shell, recipe));

        if (_status.Installed is not null)
        {
            // Receita bloqueada depois de instalada: só resta voltar.
            var blocked = recipe.Status == RecipeStatus.Broken;
            var changed = _status.Build == BuildCompatibility.Changed;
            if (!blocked) yield return new ScreenAction(changed ? Texts.PlayAnyway : Standalone ? Texts.OpenProgram : Texts.PlayCoop, new ActionCommand(Shell, PlayAsync), true);
            if ((changed || _played?.Mod == ModHealth.Broken) && !blocked) yield return new ScreenAction(Texts.LookForUpdate, new ActionCommand(Shell, OpenModPage), false);
            yield return new ScreenAction(Standalone ? Texts.RemoveProgram : Texts.Restore, new ActionCommand(Shell, RestoreAsync), blocked);
        }
        else if (recipe.Status != RecipeStatus.Broken)
        {
            if (_status.Game is null) yield return Action(Texts.PointToFolder, pickFolder, primary: true);
            else
            {
                yield return Action(Standalone ? Texts.InstallProgram : Texts.InstallCoop, () =>
                {
                    CoopService.CheckBeforeDownload(_status);
                    Shell.Go(new PlanScreen(Shell, _status));
                }, primary: true);
                if (!Standalone) yield return Action(Texts.ChangeFolder, pickFolder);
            }
        }

        if (Shell.Service.HasSaveCopies(_status)) yield return new ScreenAction(Texts.SavesOpen, new ActionCommand(Shell, () => SavesScreen.OpenAsync(Shell, _status)), false);
        yield return Action(Texts.GoBack, Back, primary: recipe.Status == RecipeStatus.Broken && _status.Installed is null);
    }

    private Task PlayAsync()
    {
        // O jogo, o mod ou o launcher mudou desde o último teste, ou ele não chegou a rodar.
        if (Shell.Service.NeedsSelfTest(_status)) return SelfTestRun.StartAsync(Shell, _status, Play);
        Play();
        return Task.CompletedTask;
    }

    private void Play()
    {
        var needsCode = _status.Recipe.Launch.NeedsPhotonAppId && Shell.Service.Settings.PhotonAppId is null;
        Shell.Go(needsCode ? new PhotonScreen(Shell, _status) : new PadsScreen(Shell, _status));
    }

    private Task OpenModPage()
    {
        // O último pacote é o mod; os anteriores são dependências dele.
        var mod = _status.Recipe.Packages[^1];
        return PackageReference.TryParse(mod.Source, mod.Ref, out var reference) ? Shell.OpenPage(reference.PageUri) : Task.CompletedTask;
    }

    private async Task RestoreAsync()
    {
        var changes = await Shell.Service.FindChangesAsync(_status);
        if (changes.Count > 0) Shell.Go(new RestoreScreen(Shell, _status, changes));
        else await RestoreScreen.RunAsync(Shell, _status, RestoreMode.KeepChanged);
    }
}
