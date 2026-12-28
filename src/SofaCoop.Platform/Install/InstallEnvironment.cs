using System.ComponentModel;
using System.Diagnostics;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Platform.Install;

/// <summary>Perguntas ao Windows antes de instalar. Trocável nos testes.</summary>
public class InstallEnvironment
{
    public virtual long FreeBytes(string folder) => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;

    public virtual bool IsRunning(string executablePath)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executablePath));
        try
        {
            return processes.Any(p => MayBe(p, executablePath));
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    public virtual string BackupRootFolder(BackupRoot root) => root switch
    {
        BackupRoot.Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        BackupRoot.RoamingAppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        BackupRoot.LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        BackupRoot.LocalLowAppData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow"),
        _ => throw new ArgumentOutOfRangeException(nameof(root)),
    };

    private static bool MayBe(Process process, string executablePath)
    {
        try
        {
            return process.MainModule?.FileName is not { } file || file.Equals(executablePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // Sem acesso ao processo (outro usuário ou administrador): mesmo nome basta para não arriscar.
            return true;
        }
    }
}
