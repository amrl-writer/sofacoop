using System.Globalization;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Games;

namespace SofaCoop.App.Screens;

/// <summary>Jogo do catálogo em que o launcher não instala nada: diz como é o coop dele e abre pela Steam.</summary>
public sealed class GameInfoScreen : Screen
{
    private readonly CatalogItem _item;

    public GameInfoScreen(Shell shell, CatalogItem item) : base(shell)
    {
        _item = item;
        Art = new GameArt(shell.Service.Covers, item.Name, item.AppId, item.Entry, cancellation: Leaving);
        SetBackdrop(Art);
        var entry = item.Entry!;
        var local = entry.Has(GameTraits.Local);
        Good = !local ? null : entry.Has(GameTraits.Split) ? Texts.InfoSplit : entry.Has(GameTraits.Together) ? Texts.InfoTogether : Texts.InfoSameScreen;
        Warning = local ? null : entry.Has(GameTraits.OnlineCoop) ? Texts.InfoOnlineOnly : entry.Has(GameTraits.Multiplayer) ? Texts.InfoOnlinePlay : Texts.InfoSolo;
        Facts = Describe(entry).ToList();

        var id = item.AppId.ToString(CultureInfo.InvariantCulture);
        ScreenAction Open(string text, string address, bool primary) => new(text, new ActionCommand(shell, () =>
        {
            // A partida anterior não deve trazer o launcher por cima deste jogo.
            shell.StartPlaying();
            return shell.OpenPage(new Uri(address + id));
        }), primary);
        var installed = shell.Service.IsInSteam(item.AppId);
        var canInstall = !installed && (item.Owned || entry.Has(GameTraits.Free));
        List<ScreenAction> actions = [];
        if (installed) actions.Add(Open(Texts.OpenGame, "steam://rungameid/", true));
        if (canInstall) actions.Add(Open(Texts.InstallFromSteam, "steam://install/", true));
        actions.Add(Open(Texts.SeeInStore, "steam://store/", !installed && !canInstall));
        actions.Add(new ScreenAction(Texts.GoBack, new ActionCommand(shell, Back), false));
        Actions = actions;
    }

    public override string Title => _item.Name;

    public GameArt Art { get; }

    public string? Good { get; }

    public string? Warning { get; }

    public IReadOnlyList<string> Facts { get; }

    public IReadOnlyList<ScreenAction> Actions { get; }

    private static IEnumerable<string> Describe(GameEntry entry)
    {
        if (entry.Has(GameTraits.LocalCoop)) yield return Texts.FactLocalCoop;
        if (entry.Has(GameTraits.LocalVersus)) yield return Texts.FactLocalVersus;
        if (entry.Has(GameTraits.OnlineCoop)) yield return Texts.FactOnlineCoop;
        if (entry.Has(GameTraits.Multiplayer)) yield return Texts.FactOnline;
        yield return entry.Has(GameTraits.FullPad) ? Texts.FactFullPad : entry.Has(GameTraits.PartialPad) ? Texts.FactPartialPad : Texts.FactNoPad;
        if (entry.Has(GameTraits.Free)) yield return Texts.FactFree;
        if (entry.Reviews > 0) yield return Texts.Format(Texts.FactReviews, entry.Positive, entry.Reviews);
        yield return Texts.FactSource;
    }
}
