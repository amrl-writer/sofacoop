using Microsoft.Win32;

namespace SofaCoop.Platform.Files;

public static class UserFolders
{
    /// <summary>A pasta Downloads, onde quer que a pessoa a tenha posto.</summary>
    public static string? Downloads() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}", null) is string { Length: > 0 } path
        ? path
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
}
