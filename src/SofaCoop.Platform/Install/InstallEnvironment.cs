using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Platform.Install;

/// <summary>Perguntas ao Windows antes de instalar. Trocável nos testes.</summary>
public partial class InstallEnvironment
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

    /// <summary>Com a Steam aberta na tela de escolher conta, o jogo abre e fecha. Sem conseguir conferir, não atrapalha.</summary>
    public virtual bool IsSteamSignedIn => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", null) is not 0;

    public virtual DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <summary>Quanto esperar um programa terminar de fechar antes de dizer que está aberto.</summary>
    public virtual TimeSpan CloseGrace => TimeSpan.FromSeconds(3);

    /// <summary>Quase sempre uma pasta. Na nuvem da Steam, uma por conta.</summary>
    public virtual IReadOnlyList<string> BackupRootFolders(BackupRoot root) => root switch
    {
        BackupRoot.Documents => [Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)],
        BackupRoot.RoamingAppData => [Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)],
        BackupRoot.LocalAppData => [Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)],
        BackupRoot.LocalLowAppData => [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow")],
        BackupRoot.SteamCloud => SteamLibrary.Detect().CloudFolders(),
        _ => throw new ArgumentOutOfRangeException(nameof(root)),
    };

    /// <summary>
    /// Pergunta direto ao Windows. <see cref="Process.MainModule"/> vem vazio ou como ntdll.dll logo que o programa abre,
    /// e um programa que já fechou pode continuar na lista por um instante.
    /// </summary>
    private static bool MayBe(Process process, string executablePath)
    {
        using var handle = OpenProcess(QueryLimitedInformation | Synchronize, false, process.Id);
        // Sem acesso ao processo (outro usuário ou sistema): mesmo nome basta para não arriscar.
        if (handle.IsInvalid) return Marshal.GetLastPInvokeError() != ProcessGone;
        if (WaitForSingleObject(handle, 0) == Finished) return false;

        var path = new char[MaxPathLength];
        var length = path.Length;
        return !QueryFullProcessImageName(handle, 0, path, ref length) || IsSameFile(new string(path, 0, length), executablePath);
    }

    /// <summary>A biblioteca da Steam pode estar atrás de uma junction, e o Windows responde com a pasta de verdade.</summary>
    private static bool IsSameFile(string running, string expected)
    {
        if (running.Equals(expected, StringComparison.OrdinalIgnoreCase)) return true;
        if (!File.Exists(expected)) return false;
        // Sem conseguir conferir, o mesmo nome basta para não arriscar.
        return FinalPath(running) is not { } a || FinalPath(expected) is not { } b || a.Equals(b, StringComparison.OrdinalIgnoreCase);
    }

    private static string? FinalPath(string file)
    {
        try
        {
            using var handle = File.OpenHandle(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var path = new char[MaxPathLength];
            var length = GetFinalPathNameByHandle(handle, path, path.Length, 0);
            return length > 0 && length < path.Length ? new string(path, 0, length) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private const int QueryLimitedInformation = 0x1000;
    private const int Synchronize = 0x100000;
    private const int ProcessGone = 87; // ERROR_INVALID_PARAMETER: o número do processo não existe mais.
    private const uint Finished = 0;
    private const int MaxPathLength = 32768;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeProcessHandle OpenProcess(int access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);

    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetFinalPathNameByHandle(SafeFileHandle handle, [Out] char[] path, int length, int flags);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryFullProcessImageName(SafeProcessHandle handle, int flags, [Out] char[] path, ref int length);
}
