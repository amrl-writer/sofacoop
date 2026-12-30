using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace SofaCoop.Platform.Input;

/// <summary>Acha e abre aparelhos direto no Windows.</summary>
internal static partial class HidDevice
{
    /// <summary>Lê fabricante, modelo e ligação do endereço que o Windows dá ao aparelho.</summary>
    public static bool TryParsePath(string path, out int vendorId, out int productId, out bool bluetooth)
    {
        var match = PathPattern().Match(path);
        // Por Bluetooth o fabricante vem com um prefixo de quatro dígitos: vid&0002054c.
        bluetooth = match.Groups["bt"].Success;
        (vendorId, productId) = match.Success ? (Hex(match.Groups["vid"].ValueSpan), Hex(match.Groups["pid"].ValueSpan)) : (0, 0);
        return match.Success;
    }

    public static IReadOnlyList<string> List()
    {
        HidD_GetHidGuid(out var hid);
        return List(hid);
    }

    public static IReadOnlyList<string> List(Guid kind)
    {
        if (CM_Get_Device_Interface_List_Size(out var length, in kind, null, 0) != 0 || length <= 1) return [];
        var buffer = new char[length];
        return CM_Get_Device_Interface_List(in kind, null, buffer, length, 0) == 0
            ? new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : []; // A lista cresceu no meio. A próxima volta pega.
    }

    public static SafeFileHandle Open(string path, bool write, bool overlapped = true) =>
        CreateFile(path, write ? GenericRead | GenericWrite : GenericRead, ShareReadWrite, 0, OpenExisting, overlapped ? Overlapped : 0, 0);

    /// <summary>Tamanho exato de um relatório. Um espaço maior pode receber vários de uma vez, e só o primeiro seria lido.</summary>
    public static int ReportLength(SafeFileHandle handle)
    {
        if (!HidD_GetPreparsedData(handle, out var data)) return 0;
        try
        {
            var caps = new ushort[32];
            return HidP_GetCaps(data, caps) == HidSuccess ? caps[2] : 0;
        }
        finally
        {
            HidD_FreePreparsedData(data);
        }
    }

    private static int Hex(ReadOnlySpan<char> text) => int.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private const int HidSuccess = 0x00110000;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000;

    [GeneratedRegex("vid(_|(?<bt>&[0-9a-f]{4}))(?<vid>[0-9a-f]{4})[&_]pid[_&](?<pid>[0-9a-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();

    [LibraryImport("hid.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void HidD_GetHidGuid(out Guid guid);

    [LibraryImport("hid.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool HidD_GetPreparsedData(SafeFileHandle device, out nint data);

    [LibraryImport("hid.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool HidD_FreePreparsedData(nint data);

    [LibraryImport("hid.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int HidP_GetCaps(nint data, [Out] ushort[] caps);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CM_Get_Device_Interface_List_Size(out int length, in Guid kind, string? device, int flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CM_Get_Device_Interface_List(in Guid kind, string? device, [Out] char[] buffer, int length, int flags);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);
}
