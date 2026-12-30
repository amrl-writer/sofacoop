using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using SofaCoop.Core;

namespace SofaCoop.Platform.Input;

/// <summary>
/// DualSense e DualShock 4, por cabo ou Bluetooth. Só escuta: não manda nada ao controle,
/// para não mudar o modo dele por baixo do jogo. Os que o XInput já vê ficam com <see cref="XInputReader"/>.
/// </summary>
/// <param name="ownPads">Quantos controles de Xbox o próprio SofaCoop está mostrando ao Windows.</param>
public sealed partial class PlayStationReader(Func<int> ownPads) : IDisposable
{
    private const long ScanMilliseconds = 1000;
    private const int ParentsToCheck = 3;
    private readonly ConcurrentDictionary<string, PadState> _pads = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Task> _listening = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    private Task _scan = Task.CompletedTask;
    private long _scanAt;
    private volatile bool _mirrored;
    private volatile HashSet<string> _virtual = [];

    public IReadOnlyList<(string Device, PadState State)> Read()
    {
        // Procurar aparelhos leva tempo; fora da tela para não travar a animação.
        if (Environment.TickCount64 >= _scanAt && _scan.IsCompleted && !_stop.IsCancellationRequested)
        {
            _scanAt = Environment.TickCount64 + ScanMilliseconds;
            _scan = Task.Run(Scan);
        }

        // DS4Windows e parecidos mostram cada controle de novo como se fosse de Xbox. Contar os dois criaria um jogador a mais.
        if (_mirrored) return [];
        var pads = _pads.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(p => (Device: p.Key, State: p.Value)).ToList();
        // Também há quem imite um DualShock 4. O de verdade, estando à vista, vale mais que a imitação.
        var real = pads.Where(p => !_virtual.Contains(p.Device)).ToList();
        return real.Count > 0 ? real : pads;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    /// <summary>Lê fabricante, modelo e ligação do endereço que o Windows dá ao aparelho.</summary>
    internal static bool TryParsePath(string path, out int productId, out bool bluetooth)
    {
        return HidDevice.TryParsePath(path, out var vendorId, out productId, out bluetooth) && PlayStationReport.IsSupported(vendorId, productId);
    }

    /// <summary>Transforma o endereço do aparelho no nome que o Windows usa na árvore de aparelhos.</summary>
    internal static string? ToInstanceId(string path)
    {
        var end = path.LastIndexOf("#{", StringComparison.Ordinal);
        return path.StartsWith(@"\\?\", StringComparison.Ordinal) && end > 4 ? path[4..end].Replace('#', '\\') : null;
    }

    /// <summary>Controle criado por programa: pende direto da raiz do Windows, não de uma porta USB ou do Bluetooth.</summary>
    private static bool IsVirtual(string path)
    {
        if (ToInstanceId(path) is not { } id || CM_Locate_DevNode(out var node, id, 0) != 0) return false;
        var name = new char[256];
        for (var i = 0; i < ParentsToCheck; i++)
        {
            if (CM_Get_Parent(out node, node, 0) != 0 || CM_Get_Device_ID(node, name, name.Length, 0) != 0) return false;
            if (new string(name).StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    private void Scan()
    {
        var own = ownPads();
        var devices = HidDevice.List();
        // Os que o próprio SofaCoop criou para os Joy-Cons não são espelho de ninguém.
        _mirrored = devices.Count(p => p.Contains("&IG_", StringComparison.OrdinalIgnoreCase) && IsVirtual(p)) > own;
        _virtual = devices.Where(p => TryParsePath(p, out _, out _) && IsVirtual(p)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in devices)
            if (TryParsePath(path, out var productId, out var bluetooth) && (!_listening.TryGetValue(path, out var task) || task.IsCompleted))
                _listening[path] = ListenAsync(path, productId, bluetooth, _stop.Token);
    }

    private async Task ListenAsync(string path, int productId, bool bluetooth, CancellationToken stop)
    {
        try
        {
            using var handle = HidDevice.Open(path, write: false);
            if (handle.IsInvalid || HidDevice.ReportLength(handle) is not (> 0 and var length)) return;
            await using var stream = new FileStream(handle, FileAccess.Read, 0, isAsync: true);
            var report = new byte[length];
            while (await stream.ReadAsync(report, stop).ConfigureAwait(false) is > 0 and var read)
                if (PlayStationReport.TryRead(productId, bluetooth, report.AsSpan(0, read), out var buttons, out var x, out var y))
                    _pads[path] = new PadState(0, buttons, x, y, PlayStation: true);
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

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CM_Locate_DevNode(out uint node, string id, int flags);

    [LibraryImport("cfgmgr32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CM_Get_Parent(out uint parent, uint node, int flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_IDW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CM_Get_Device_ID(uint node, [Out] char[] name, int length, int flags);
}
