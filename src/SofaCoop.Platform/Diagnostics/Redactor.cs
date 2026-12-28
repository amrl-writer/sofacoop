using System.Text.RegularExpressions;

namespace SofaCoop.Platform.Diagnostics;

/// <summary>Tira do diagnóstico o que identifica a pessoa.</summary>
public sealed partial class Redactor(string userName, string machineName, string profileFolder)
{
    public static Redactor ForCurrentUser() =>
        new(Environment.UserName, Environment.MachineName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public string Clean(string text)
    {
        foreach (var form in new[] { profileFolder, profileFolder.Replace('\\', '/'), profileFolder.Replace("\\", "\\\\", StringComparison.Ordinal) })
            if (form.Length > 3) text = text.Replace(form, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        text = AnyProfile().Replace(text, "$1<usuário>");
        text = Word(text, userName, "<usuário>");
        text = Word(text, machineName, "<computador>");
        text = SteamId().Replace(text, "<steamid>");
        text = Email().Replace(text, "<e-mail>");
        text = Secret().Replace(text, "$1<removido>");
        return text;
    }

    private static string Word(string text, string word, string replacement) =>
        word.Length < 2 ? text : Regex.Replace(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(word)}(?![\p{{L}}\p{{N}}])", replacement, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"([A-Za-z]:[\\/]+Users[\\/]+)[^\\/\r\n""]+", RegexOptions.IgnoreCase)] private static partial Regex AnyProfile();
    [GeneratedRegex(@"\b7656119\d{10}\b")] private static partial Regex SteamId();
    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.-]+")] private static partial Regex Email();
    [GeneratedRegex(@"((?:api[_-]?key|token|password|senha|authorization)\s*[=:]\s*)\S+(?: \S{16,})?", RegexOptions.IgnoreCase)] private static partial Regex Secret();
}
