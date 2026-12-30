using System.Collections.Concurrent;
using SofaCoop.Core.JoyCons;
using SofaCoop.Platform.Input;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace SofaCoop.Platform.JoyCons;

/// <summary>
/// Joy-Con do primeiro Switch. Faz o pareamento que a pessoa faria nas configurações do Windows e lê o aparelho que ele cria.
/// </summary>
public sealed class JoyCon1Source : IJoyConSource
{
    private const int ScanMilliseconds = 1000;
    private const int StaleMilliseconds = 5000;
    private const int Insistence = 5;
    private const byte SimpleReport = 0x3F;
    private readonly ConcurrentDictionary<string, Task> _listening = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _pairing = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _stop = new();
    private readonly Action<string> _log;
    private readonly Timer _timer;
    private readonly Lock _gate = new();
    private DeviceWatcher? _watcher;
    private readonly ConcurrentDictionary<string, DeviceInformation> _found = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DeviceInformation> _stale = new(StringComparer.Ordinal);
    private volatile bool _wanted;
    private volatile bool _newOnes;
    private long _staleAt;

    public JoyCon1Source(Action<string> log)
    {
        _log = log;
        _timer = new Timer(_ => Scan(), null, ScanMilliseconds, ScanMilliseconds);
    }

    public event Action<IJoyCon>? Arrived;

    public event Action<IJoyCon, JoyConState>? Moved;

    public event Action<IJoyCon>? Left;

    /// <summary>Quem responde pelo Bluetooth é <see cref="JoyCon2Source"/>: o rádio é o mesmo.</summary>
    public bool Available => false;

    public bool Stale => _newOnes && !_stale.IsEmpty;

    public async Task ForgetStaleAsync()
    {
        foreach (var (id, device) in _stale)
        {
            try
            {
                var result = await device.Pairing.UnpairAsync();
                _log($"Joy-Con 1: pareamento antigo desfeito: {result.Status}");
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log($"Joy-Con 1: pareamento antigo continua: {ex.Message}");
            }

            _stale.TryRemove(id, out _);
        }
    }

    public void Search(bool newOnes, IReadOnlyCollection<string> known)
    {
        // Um já pareado volta com o Windows; basta ficar de olho.
        _wanted = newOnes || known.Any(id => id.StartsWith("1:", StringComparison.Ordinal));
        if (_newOnes == newOnes) return;
        _newOnes = newOnes;
        lock (_gate)
        {
            if (newOnes) StartWatching();
            else StopWatching();
        }
    }

    private void StartWatching()
    {
        if (_watcher is not null || _stop.IsCancellationRequested) return;
        _found.Clear();
        try
        {
            var watcher = DeviceInformation.CreateWatcher(BluetoothDevice.GetDeviceSelectorFromPairingState(false));
            watcher.Added += (_, device) => OnFound(device);
            // O nome às vezes chega só depois do aparelho.
            watcher.Updated += (_, update) =>
            {
                if (!_found.TryGetValue(update.Id, out var device)) return;
                device.Update(update);
                OnFound(device);
            };
            watcher.Removed += (_, update) => _found.TryRemove(update.Id, out DeviceInformation? _);
            watcher.Start();
            _watcher = watcher;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A próxima passada tenta de novo.
            _log($"Joy-Con 1: a procura não começou: {ex.Message}");
        }
    }

    private void StopWatching()
    {
        if (_watcher is not { } old) return;
        _watcher = null;
        if (old.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted) old.Stop();
    }

    public void Dispose()
    {
        Search(false, []);
        _timer.Dispose();
        _stop.Cancel();
        _stop.Dispose();
    }

    /// <summary>O mesmo a cada conexão: o final do endereço muda, mas o miolo é do aparelho.</summary>
    internal static bool TryIdentify(string path, out JoyConSide side)
    {
        side = default;
        return HidDevice.TryParsePath(path, out var vendor, out var product, out _) && JoyCon1Protocol.TryIdentify(vendor, product, out side);
    }

    private async void OnFound(DeviceInformation device)
    {
        _found[device.Id] = device;
        if (!_newOnes || !JoyCon1Protocol.IsName(device.Name) || !_pairing.TryAdd(device.Id, true)) return;
        try
        {
            var custom = device.Pairing.Custom;
            custom.PairingRequested += (_, e) => e.Accept();
            var result = await custom.PairAsync(DevicePairingKinds.ConfirmOnly);
            _log($"Joy-Con 1: pareamento {result.Status}");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log($"Joy-Con 1: pareamento falhou: {ex.Message}");
        }
        finally
        {
            _pairing.TryRemove(device.Id, out _);
        }
    }

    private void Scan()
    {
        if (!_wanted || _stop.IsCancellationRequested) return;
        if (_newOnes)
        {
            lock (_gate)
            {
                // A procura do Windows dura uns 30 segundos e para. Também não volta sozinha se o Bluetooth estava desligado.
                if (_pairing.IsEmpty && _watcher?.Status is DeviceWatcherStatus.EnumerationCompleted or DeviceWatcherStatus.Stopped or DeviceWatcherStatus.Aborted) StopWatching();
                if (_newOnes) StartWatching();
            }

            if (Environment.TickCount64 >= _staleAt)
            {
                _staleAt = Environment.TickCount64 + StaleMilliseconds;
                _ = FindStaleAsync();
            }
        }

        foreach (var path in HidDevice.List())
            if (TryIdentify(path, out var side) && (!_listening.TryGetValue(path, out var task) || task.IsCompleted))
                _listening[path] = Task.Run(() => ListenAsync(path, side));
    }

    private async Task FindStaleAsync()
    {
        try
        {
            foreach (var device in await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(true)))
            {
                if (!JoyCon1Protocol.IsName(device.Name)) continue;
                using var bluetooth = await BluetoothDevice.FromIdAsync(device.Id);
                if (bluetooth?.ConnectionStatus == BluetoothConnectionStatus.Disconnected) _stale[device.Id] = device;
                else _stale.TryRemove(device.Id, out _);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log($"Joy-Con 1: não deu para ver os pareados: {ex.Message}");
        }
    }

    /// <summary>Um pedido perdido deixaria o Joy-Con conectado e mudo.</summary>
    private static async Task AskFullModeAsync(FileStream stream, Func<bool> done, CancellationToken stop)
    {
        try
        {
            for (var i = 0; i < Insistence && !done(); i++)
            {
                await stream.WriteAsync(JoyCon1Protocol.FullMode(i), stop).ConfigureAwait(false);
                await Task.Delay(1000, stop).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException)
        {
            // Caiu agora: a leitura avisa.
        }
    }

    private async Task ListenAsync(string path, JoyConSide side)
    {
        Connection? joyCon = null;
        try
        {
            var stop = _stop.Token;
            using var handle = HidDevice.Open(path, write: true);
            if (handle.IsInvalid || HidDevice.ReportLength(handle) is not (> 0 and var length)) return;
            await using var stream = new FileStream(handle, FileAccess.ReadWrite, 0, isAsync: true);
            var (report, stick, full) = (new byte[length], new StickScale(), false);
            var asking = AskFullModeAsync(stream, () => full, stop);
            while (await stream.ReadAsync(report, stop).ConfigureAwait(false) is > 0 and var read)
            {
                if (!JoyCon1Protocol.TryReadReport(side, report.AsSpan(0, read), stick, out var state))
                {
                    // Voltou ao modo simples no meio do uso, sem a alavanca inteira.
                    if (report[0] == SimpleReport && asking.IsCompleted)
                    {
                        full = false;
                        asking = AskFullModeAsync(stream, () => full, stop);
                    }

                    continue;
                }

                full = true;
                if (joyCon is null)
                {
                    joyCon = new Connection("1:" + path, side, stream);
                    _log($"Joy-Con 1: {side} conectado");
                    Arrived?.Invoke(joyCon);
                }

                Moved?.Invoke(joyCon, state);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException)
        {
            // Desligado, sem bateria ou tomado por outro programa. A procura tenta de novo.
        }
        finally
        {
            if (joyCon is not null)
            {
                _log($"Joy-Con 1: {side} saiu");
                Left?.Invoke(joyCon);
            }
        }
    }

    private sealed class Connection(string id, JoyConSide side, FileStream stream) : IJoyCon
    {
        private int _count;

        public string Id => id;

        public JoyConSide Side => side;

        public async void ShowPlayer(int player)
        {
            try
            {
                await stream.WriteAsync(JoyCon1Protocol.Lights(Interlocked.Increment(ref _count), player)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or UnauthorizedAccessException)
            {
                // Caiu agora: a leitura avisa.
            }
        }
    }
}
