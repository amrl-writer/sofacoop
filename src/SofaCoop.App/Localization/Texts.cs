using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;
using SofaCoop.Core.Recipes;

namespace SofaCoop.App.Localization;

/// <summary>Textos da interface. Para traduzir, crie Texts.&lt;idioma&gt;.resx ao lado de Texts.resx.</summary>
public static class Texts
{
    private static readonly ResourceManager Resources = new(typeof(Texts));

    public static string AppName => Get();
    public static string Confirm => Get();
    public static string TabCoop => Get();
    public static string TabOwned => Get();
    public static string TabPopular => Get();
    public static string TabPrograms => Get();
    public static string ScreenUnknown => Get();
    public static string StatusNative => Get();
    public static string TagSolo => Get();
    public static string TagOnline => Get();
    public static string InfoOnlinePlay => Get();
    public static string InfoSolo => Get();
    public static string FactOnline => Get();
    public static string LabelPlayers => Get();
    public static string LabelScreen => Get();
    public static string LabelStatus => Get();
    public static string HintTabs => Get();
    public static string GoBack => Get();
    public static string Cancel => Get();
    public static string TryAgain => Get();
    public static string CopyDiagnostics => Get();
    public static string Copied => Get();
    public static string LibraryRecovered => Get();
    public static string Settings => Get();
    public static string StatusReady => Get();
    public static string StatusNotInstalled => Get();
    public static string StatusGameMissing => Get();
    public static string StatusBlocked => Get();
    public static string Players => Get();
    public static string PlayersExact => Get();
    public static string InstallCoop => Get();
    public static string PlayCoop => Get();
    public static string PlayAnyway => Get();
    public static string LookForUpdate => Get();
    public static string Restore => Get();
    public static string PointToFolder => Get();
    public static string ChangeFolder => Get();
    public static string HowToPlay => Get();
    public static string GameMissingHint => Get();
    public static string ExperimentalHint => Get();
    public static string BuildChangedHint => Get();
    public static string GameOpening => Get();
    public static string RestoredClean => Get();
    public static string RestoredKept => Get();
    public static string RestoredAside => Get();
    public static string SelfTestTitle => Get();
    public static string SelfTestHint => Get();
    public static string SelfTestPassed => Get();
    public static string SelfTestLeaked => Get();
    public static string SelfTestModFailed => Get();
    public static string SelfTestUnclear => Get();
    public static string ExperimentalTested => Get();
    public static string InstalledNow => Get();
    public static string PlanTitle => Get();
    public static string PlanDownload => Get();
    public static string PlanBy => Get();
    public static string PlanBackup => Get();
    public static string PlanInstall => Get();
    public static string PlanUndo => Get();
    public static string PlanStart => Get();
    public static string ProgressDownloading => Get();
    public static string ProgressInstalling => Get();
    public static string ProgressRestoring => Get();
    public static string ProgressCanCancel => Get();
    public static string ProgressDontClose => Get();
    public static string RestoreTitle => Get();
    public static string RestoreExplain => Get();
    public static string RestoreSetAside => Get();
    public static string RestoreKeep => Get();
    public static string MoreFiles => Get();
    public static string PadsTitle => Get();
    public static string PadsHint => Get();
    public static string PadsNeed => Get();
    public static string PadsNeedCopies => Get();
    public static string PlayersCount => Get();
    public static string LayoutChoice => Get();
    public static string LayoutSideBySide => Get();
    public static string LayoutStacked => Get();
    public static string LayoutOneBelow => Get();
    public static string LayoutOneLeft => Get();
    public static string PadSlot => Get();
    public static string PadConnected => Get();
    public static string PadMissing => Get();
    public static string OpenGame => Get();
    public static string FolderTitle => Get();
    public static string FolderDrives => Get();
    public static string FolderUp => Get();
    public static string FolderHint => Get();
    public static string FolderUse => Get();
    public static string FullScreenOn => Get();
    public static string FullScreenOff => Get();
    public static string OpenPads => Get();
    public static string JoyConTitle => Get();
    public static string JoyConSync => Get();
    public static string JoyConPair => Get();
    public static string JoyConSingle => Get();
    public static string JoyConNeedsDriver => Get();
    public static string JoyConDriverHint => Get();
    public static string JoyConNoBluetooth => Get();
    public static string JoyConInstall => Get();
    public static string JoyConDone => Get();
    public static string JoyConRegroup => Get();
    public static string JoyConPreparing => Get();
    public static string JoyConMissing => Get();
    public static string JoyConIsPair => Get();
    public static string JoyConForget => Get();
    public static string JoyConLeft => Get();
    public static string JoyConRight => Get();
    public static string JoyConWaiting => Get();
    public static string OpenDataFolder => Get();
    public static string Quit => Get();
    public static string AboutVersion => Get();
    public static string AboutPrivacy => Get();
    public static string ErrorTitle => Get();
    public static string ErrorNext => Get();
    public static string SearchTitle => Get();
    public static string SearchHint => Get();
    public static string SearchCount => Get();
    public static string SearchNothing => Get();
    public static string KeySpace => Get();
    public static string KeyErase => Get();
    public static string FilterAll => Get();
    public static string FilterReady => Get();
    public static string FilterOwned => Get();
    public static string FilterSameScreen => Get();
    public static string FilterFree => Get();
    public static string FilterRecomps => Get();
    public static string FilterEmulators => Get();
    public static string TagInstalled => Get();
    public static string TagSameScreen => Get();
    public static string TagOnlineOnly => Get();
    public static string InfoSameScreen => Get();
    public static string InfoOnlineOnly => Get();
    public static string FactLocalCoop => Get();
    public static string FactLocalVersus => Get();
    public static string FactOnlineCoop => Get();
    public static string FactFullPad => Get();
    public static string FactPartialPad => Get();
    public static string FactNoPad => Get();
    public static string FactFree => Get();
    public static string FactReviews => Get();
    public static string FactSource => Get();
    public static string InstallFromSteam => Get();
    public static string SeeInStore => Get();
    public static string InstallProgram => Get();
    public static string OpenProgram => Get();
    public static string RemoveProgram => Get();
    public static string ProgramRemoved => Get();
    public static string InstalledSuffix => Get();
    public static string CategoryRecomp => Get();
    public static string CategoryEmulator => Get();
    public static string CategoryFree => Get();
    public static string StandaloneHint => Get();
    public static string PlanRemove => Get();
    public static string PlayerUses => Get();
    public static string KeyboardMouse => Get();
    public static string ProgressOpening => Get();
    public static string ProgressOpeningHint => Get();
    public static string ManualTitle => Get();
    public static string ManualWhy => Get();
    public static string ManualOther => Get();
    public static string PlayOriginalChanged => Get();
    public static string ManualOpen => Get();
    public static string ManualStep1 => Get();
    public static string ManualStep2 => Get();
    public static string ManualStep3 => Get();
    public static string PlanCopies => Get();
    public static string PlanCopiesSaves => Get();
    public static string PlanCopiesUndo => Get();
    public static string PhotonTitle => Get();
    public static string PhotonWhy => Get();
    public static string PhotonStep1 => Get();
    public static string PhotonStep2 => Get();
    public static string PhotonStep3 => Get();
    public static string PhotonStep4 => Get();
    public static string PhotonOpen => Get();
    public static string PhotonPaste => Get();
    public static string PhotonInvalid => Get();
    public static string PhotonSaved => Get();
    public static string PhotonChange => Get();

    public static string ScreenSplit => Get();
    public static string ScreenTogether => Get();
    public static string ScreenWindows => Get();
    public static string ScreenVaries => Get();
    public static string ScreenSplitLong => Get();
    public static string ScreenTogetherLong => Get();
    public static string ScreenWindowsLong => Get();
    public static string ScreenVariesLong => Get();
    public static string InfoSplit => Get();
    public static string InfoTogether => Get();
    public static string PlayNeverOpened => Get();
    public static string PlayProgramNeverOpened => Get();
    public static string PlayClosedEarly => Get();
    public static string SaveReturned => Get();
    public static string SavesOpen => Get();
    public static string SavesTitle => Get();
    public static string SavesExplain => Get();
    public static string SavesNone => Get();
    public static string SavesConfirm => Get();
    public static string SavesUse => Get();
    public static string SavesOlder => Get();
    public static string SavesProgress => Get();
    public static string SavesDone => Get();
    public static string SaveFromMatch => Get();
    public static string SaveFromInstall => Get();
    public static string PlayModBroken => Get();
    public static string PlayModMissing => Get();

    public static string Format(string text, params object[] values) => string.Format(CultureInfo.CurrentCulture, text, values);

    public static string PlayerCount(PlayerRange players) =>
        players.Min == players.Max ? Format(PlayersExact, players.Max) : Format(Players, players.Min, players.Max);

    public static string Category(RecipeCategory category) => category switch
    {
        RecipeCategory.Recomp => CategoryRecomp,
        RecipeCategory.Emulator => CategoryEmulator,
        _ => CategoryFree,
    };

    public static string Screen(ScreenKind kind) => kind switch
    {
        ScreenKind.Split => ScreenSplit,
        ScreenKind.Together => ScreenTogether,
        ScreenKind.Windows => ScreenWindows,
        _ => ScreenVaries,
    };

    public static string ScreenLong(ScreenKind kind) => kind switch
    {
        ScreenKind.Split => ScreenSplitLong,
        ScreenKind.Together => ScreenTogetherLong,
        ScreenKind.Windows => ScreenWindowsLong,
        _ => ScreenVariesLong,
    };

    public static (string What, string Next) Error(string kind) => (Get($"Error_{kind}_What"), Get($"Error_{kind}_Next"));

    private static string Get([CallerMemberName] string key = "") =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException(key);
}
