using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;

namespace SofaCoop.App.Localization;

/// <summary>Textos da interface. Para traduzir, crie Texts.&lt;idioma&gt;.resx ao lado de Texts.resx.</summary>
public static class Texts
{
    private static readonly ResourceManager Resources = new(typeof(Texts));

    public static string AppName => Get();
    public static string Confirm => Get();
    public static string GoBack => Get();
    public static string Cancel => Get();
    public static string TryAgain => Get();
    public static string CopyDiagnostics => Get();
    public static string Copied => Get();
    public static string LibraryTitle => Get();
    public static string LibraryRecovered => Get();
    public static string Settings => Get();
    public static string StatusReady => Get();
    public static string StatusNotInstalled => Get();
    public static string StatusGameMissing => Get();
    public static string StatusBlocked => Get();
    public static string Players => Get();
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
    public static string OpenDataFolder => Get();
    public static string Quit => Get();
    public static string AboutVersion => Get();
    public static string AboutPrivacy => Get();
    public static string ErrorTitle => Get();
    public static string ErrorNext => Get();

    public static string Format(string text, params object[] values) => string.Format(CultureInfo.CurrentCulture, text, values);

    public static (string What, string Next) Error(string kind) => (Get($"Error_{kind}_What"), Get($"Error_{kind}_Next"));

    private static string Get([CallerMemberName] string key = "") =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException(key);
}
