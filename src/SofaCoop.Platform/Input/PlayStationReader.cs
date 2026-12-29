using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using SofaCoop.Core;

namespace SofaCoop.Platform.Input;

/// <summary>
/// DualSense e DualShock 4, por cabo ou Bluetooth. Só escuta: não manda nada ao controle,
/// para não mudar o modo dele por baixo do jogo. Os que o XInput já vê ficam com <see cref="XInputReader"/>.
/// </summary>
public sealed partial class PlayStationReader : IDisposable
{
    private const long ScanMilliseconds = 1000;
    private const int ReportBufferSize = 1024;
    private readonly ConcurrentDictionary<string, PadState> _pads = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Task> _listening = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    private Task _scan = Task.CompletedTask;
    private long _scanAt;

    public IReadOnlyList<(string Device, PadState State)> Read()
    {
        // Procurar aparelhos leva tempo; fora da tela para não travar a animação.
        if (Environment.TickCount64 >= _scanAt && _scan.IsCompleted && !_stop.IsCancellationRequested)
        {
            _scanAt = Environment.TickCount64 + ScanMilliseconds;
            _scan = Task.Run(Scan);
        }

        return [.. _pads.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(p => (p.Key, p.Value))];
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    /// <summary>Lê fabricante, modelo e ligação do endereço que o Windows dá ao aparelho.</summary>
    internal static bool TryParsePath(string path, out int productId, out bool bluetooth)
    {
        var match = PathPattern().Match(path);
        // Por Bluetooth o fabricante vem com um prefixo de quatro dígitos: vid&0002054c.
        bluetooth = match.Groups["bt"].Success;
        productId = match.Success ? int.Parse(match.Groups["pid"].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : 0;
        return match.Success && PlayStationReport.IsSupported(int.Parse(match.Groups["vid"].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture), productId);
    }

    internal static IReadOnlyList<string> ListDevices()
    {
        HidD_GetHidGuid(out var hid);
        if (CM_Get_Device_Interface_List_Size(out var length, in hid, null, 0) != 0 || length <= 1) return [];
        var buffer = new char[length];
        return CM_Get_Device_Interface_List(in hid, null, buffer, length, 0) == 0
            ? new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries)
            : []; // A lista cresceu no meio. A próxima volta pega.
    }

    private void Scan()
    {
        foreach (var path in ListDevices())
            if (TryParsePath(path, out var productId, out var bluetooth) && (!_listening.TryGetValue(path, out var task) || task.IsCompleted))
                _listening[path] = ListenAsync(path, productId, bluetooth, _stop.Token);
    }

    private async Task ListenAsync(string path, int productId, bool bluetooth, CancellationToken stop)
    {
        try
        {
            using var handle = CreateFile(path, GenericRead, ShareReadWrite, 0, OpenExisting, Overlapped, 0);
            if (handle.IsInvalid) return;
            await using var stream = new FileStream(handle, FileAccess.Read, 0, isAsync: true);
            var report = new byte[ReportBufferSize];
            while (await stream.ReadAsync(report, stop).ConfigureAwait(false) is > 0 and var read)
                if (PlayStationReport.TryRead(productId, bluetooth, report.AsSpan(0, read), out var buttons, out var x, out var y))
                    _pads[path] = new PadState(0, buttons, x, y);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException)
        {
            // Desligado, sem bateria ou tomado por outro programa. A procura tenta de novo.
        }
        finally
        {
            _pads.TryRemove(path, out _);
        }
    }

    private const uint GenericRead = 0x80000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;
    private const uint Overlapped = 0x40000000;

    [GeneratedRegex("vid(_|(?<bt>&[0-9a-f]{4}))(?<vid>[0-9a-f]{4})[&_]pid[_&](?<pid>[0-9a-f]{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();

    [LibraryImport("hid.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void HidD_GetHidGuid(out Guid guid);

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
