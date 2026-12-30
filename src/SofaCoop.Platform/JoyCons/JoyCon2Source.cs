using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using SofaCoop.Core.JoyCons;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Radios;
using Windows.Storage.Streams;

namespace SofaCoop.Platform.JoyCons;

/// <summary>
/// Joy-Con do Switch 2. Não passa pelo pareamento do Windows, que o derruba: escuta o anúncio dele e conecta direto.
/// Também não grava nada no controle, para não desfazer o pareamento com o console.
/// </summary>
public sealed class JoyCon2Source : IJoyConSource
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan FirstReportTimeout = TimeSpan.FromSeconds(3);
    private const int CheckMilliseconds = 250;
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMilliseconds(400);
    private readonly ConcurrentDictionary<ulong, Connection?> _connections = new();
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private readonly Action<string> _log;
    private readonly Lock _gate = new();
    private BluetoothLEAdvertisementWatcher? _watcher;
    private volatile HashSet<string> _known = [];
    private volatile bool _newOnes;
    private volatile bool _wanted;
    private volatile bool _closed;
    private volatile bool _available = true;
    private readonly Timer _timer;
    private bool _complained;
    private Radio? _radio;

    public JoyCon2Source(Action<string> log)
    {
        _log = log;
        _timer = new Timer(_ => Check(), null, CheckMilliseconds, CheckMilliseconds);
        _ = Task.Run(FindRadioAsync);
    }

    public event Action<IJoyCon>? Arrived;

    public event Action<IJoyCon, JoyConState>? Moved;

    public event Action<IJoyCon>? Left;

    public bool Available => _available;

    /// <summary>Este não passa pelo pareamento do Windows.</summary>
    public bool Stale => false;

    public Task ForgetStaleAsync() => Task.CompletedTask;

    public void Search(bool newOnes, IReadOnlyCollection<string> known)
    {
        lock (_gate)
        {
            _newOnes = newOnes;
            _known = known.ToHashSet(StringComparer.Ordinal);
            _wanted = !_closed && (newOnes || known.Any(id => id.StartsWith("2:", StringComparison.Ordinal)));
            if (_wanted) StartWatching();
            else StopWatching();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            StopWatching();
            _timer.Dispose();
            if (_radio is not null) _radio.StateChanged -= OnRadio;
        }

        foreach (var connection in _connections.Values) connection?.Close();
    }

    internal static string ToId(ulong address) => string.Create(CultureInfo.InvariantCulture, $"2:{address:X12}");

    private void StartWatching()
    {
        if (_watcher is not null || !_available) return;
        try
        {
            // Escuta passiva: não atrapalha fone nem outro controle sem fio.
            var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Passive };
            watcher.AdvertisementFilter.Advertisement.ManufacturerData.Add(new BluetoothLEManufacturerData { CompanyId = JoyCon2Protocol.Nintendo });
            watcher.Received += OnAdvertisement;
            watcher.Stopped += OnStopped;
            watcher.Start();
            _watcher = watcher;
            _complained = false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Tenta de novo no próximo instante; o registro só precisa saber uma vez.
            if (!_complained) _log($"Joy-Con 2: a procura não começou: {ex.Message}");
            _complained = true;
        }
    }

    private void StopWatching()
    {
        if (_watcher is not { } watcher) return;
        _watcher = null;
        watcher.Received -= OnAdvertisement;
        watcher.Stopped -= OnStopped;
        watcher.Stop();
    }

    /// <summary>O Windows desiste sozinho quando o rádio reinicia, como ao voltar da suspensão. <see cref="Check"/> recomeça.</summary>
    private void OnStopped(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementWatcherStoppedEventArgs args)
    {
        lock (_gate)
        {
            if (_watcher == sender) _watcher = null;
        }
    }

    private void Check()
    {
        lock (_gate)
        {
            if (_wanted && !_closed) StartWatching();
        }

        foreach (var connection in _connections.Values) connection?.CheckSilence();
    }

    private async Task FindRadioAsync()
    {
        try
        {
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            var radio = adapter is { IsLowEnergySupported: true, IsCentralRoleSupported: true } ? await adapter.GetRadioAsync() : null;
            if (radio is null)
            {
                _available = false;
                return;
            }

            lock (_gate)
            {
                if (_closed) return;
                _radio = radio;
                radio.StateChanged += OnRadio;
            }

            OnRadio(radio, null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Sem resposta do Windows, tenta mesmo assim: a procura diz se deu.
            _log($"Joy-Con 2: não deu para conferir o Bluetooth: {ex.Message}");
        }
    }

    private void OnRadio(Radio radio, object? args)
    {
        lock (_gate)
        {
            _available = radio.State == RadioState.On;
            StopWatching();
            if (_wanted && !_closed) StartWatching();
        }
    }

    private async void OnAdvertisement(BluetoothLEAdvertisementWatcher sender, BluetoothLEAdvertisementReceivedEventArgs args)
    {
        var address = args.BluetoothAddress;
        var side = default(JoyConSide);
        var pairing = false;
        if (!args.Advertisement.ManufacturerData.Any(m => m.CompanyId == JoyCon2Protocol.Nintendo && JoyCon2Protocol.TryReadAdvertisement(m.Data.ToArray(), out side, out pairing))) return;
        // Um Joy-Con só procurando o console dele pode ser de outra pessoa jogando Switch aqui perto.
        if (!(pairing && _newOnes) && !_known.Contains(ToId(address))) return;
        // O anúncio se repete várias vezes por segundo.
        if (!_connections.TryAdd(address, null)) return;

        Connection? connection = null;
        await _oneAtATime.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_closed) return;
            connection = new Connection(address, side);
            await connection.OpenAsync(args.BluetoothAddressType).WaitAsync(ConnectTimeout).ConfigureAwait(false);
            _connections[address] = connection;
            _log($"Joy-Con 2: {side} conectado");
            Arrived?.Invoke(connection);
            connection.Start(state => Moved?.Invoke(connection, state), () => Drop(connection));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // O próximo anúncio tenta de novo.
            _log($"Joy-Con 2: {side} não conectou: {ex.Message}");
            connection?.Close();
            _connections.TryRemove(address, out _);
        }
        finally
        {
            _oneAtATime.Release();
            if (_closed) connection?.Close();
        }
    }

    private void Drop(Connection connection)
    {
        if (!_connections.TryRemove(new(connection.Address, connection))) return;
        connection.Close();
        _log($"Joy-Con 2: {connection.Side} saiu");
        Left?.Invoke(connection);
    }

    private sealed class Connection(ulong address, JoyConSide side) : IJoyCon
    {
        private const int Attempts = 3;
        private const int SteadyReports = 30;
        private const int ReleaseMilliseconds = 700;
        private const int DropMilliseconds = 5000;
        private readonly StickScale _stick = new();
        private readonly SemaphoreSlim _sending = new(1, 1);
        private readonly SemaphoreSlim _answered = new(0);
        private readonly Lock _gate = new();
        private readonly List<IDisposable> _open = [];
        private BluetoothLEDevice? _device;
        private GattCharacteristic? _command;
        private Action<JoyConState>? _moved;
        private Action? _dropped;
        private readonly TaskCompletionSource _firstReport = new(TaskCreationOptions.RunContinuationsAsynchronously);
        // Guardados aqui: sem dono, o .NET os recolhe e os avisos param no meio do jogo.
        private GattCharacteristic? _answer;
        private GattCharacteristic? _input;
        private JoyConState _last;
        private long _lastAt;
        private int _repeats;
        private bool _released;
        private bool _closed;

        public ulong Address => address;

        public string Id { get; } = ToId(address);

        public JoyConSide Side => side;

        public async Task OpenAsync(BluetoothAddressType type)
        {
            _device = Keep(await BluetoothLEDevice.FromBluetoothAddressAsync(address, type)) ?? throw new IOException("o Joy-Con sumiu");
            var session = Keep(await GattSession.FromDeviceIdAsync(_device.BluetoothDeviceId));
            session.MaintainConnection = true;
            // O padrão do Windows lê só umas 16 vezes por segundo.
            var fast = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? Keep(_device.RequestPreferredConnectionParameters(BluetoothLEPreferredConnectionParameters.ThroughputOptimized)) : null;
            _ = fast;

            var services = await _device.GetGattServicesForUuidAsync(JoyCon2Protocol.Service, BluetoothCacheMode.Uncached);
            if (services.Status != GattCommunicationStatus.Success || services.Services.Count == 0) throw new IOException($"serviço: {services.Status}");
            foreach (var extra in services.Services) Keep(extra);
            var found = await services.Services[0].GetCharacteristicsAsync(BluetoothCacheMode.Uncached);
            if (found.Status != GattCommunicationStatus.Success) throw new IOException($"canais: {found.Status}");
            GattCharacteristic Find(Guid id) => found.Characteristics.FirstOrDefault(c => c.Uuid == id) ?? throw new IOException($"falta o canal {id}");

            _command = Find(JoyCon2Protocol.Command);
            _answer = Find(JoyCon2Protocol.Answer);
            _answer.ValueChanged += (_, _) => _answered.Release();
            await ListenAsync(_answer);
            foreach (var command in JoyCon2Protocol.Greeting) await SendAsync(command);
            _input = Find(JoyCon2Protocol.Input);
            _input.ValueChanged += OnReport;
            await ListenAsync(_input);
            // Conectado e mudo não serve: melhor tentar de novo.
            await _firstReport.Task.WaitAsync(FirstReportTimeout);
        }

        public void Start(Action<JoyConState> moved, Action dropped)
        {
            (_dropped, _moved) = (dropped, moved);
            _device!.ConnectionStatusChanged += OnStatus;
            // Pode ter caído antes de alguém escutar.
            OnStatus(_device, null);
        }

        /// <summary>
        /// Longe demais, ele emudece bem antes de o Windows avisar que caiu. Solta tudo e depois desiste dele.
        /// Só vale para quem já mostrou que repete o mesmo estado sem parar.
        /// </summary>
        public void CheckSilence()
        {
            if (Volatile.Read(ref _repeats) < SteadyReports) return;
            var silence = Environment.TickCount64 - Volatile.Read(ref _lastAt);
            if (silence > DropMilliseconds) _dropped?.Invoke();
            else if (silence > ReleaseMilliseconds && !_released)
            {
                _released = true;
                _moved?.Invoke(default);
            }
        }

        public async void ShowPlayer(int player)
        {
            try
            {
                await SendAsync(JoyCon2Protocol.Lights(player)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Caiu agora: o aviso de conexão cuida.
            }
        }

        public void Close()
        {
            lock (_gate)
            {
                if (_closed) return;
                _closed = true;
                _moved = null;
                if (_device is not null) _device.ConnectionStatusChanged -= OnStatus;
                // O Windows só desliga o Joy-Con quando tudo que o segura é solto.
                for (var i = _open.Count - 1; i >= 0; i--) _open[i].Dispose();
                _open.Clear();
            }
        }

        private T Keep<T>(T item) where T : class?, IDisposable?
        {
            if (item is null) return item;
            lock (_gate)
            {
                // Demorou demais e já desistiram desta conexão.
                if (_closed)
                {
                    item.Dispose();
                    throw new IOException("a conexão foi abandonada");
                }

                _open.Add(item);
            }

            return item;
        }

        private static async Task ListenAsync(GattCharacteristic channel)
        {
            var status = await channel.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify);
            if (status != GattCommunicationStatus.Success) throw new IOException($"aviso do canal: {status}");
        }

        /// <summary>Um comando por vez: o Joy-Con ignora o segundo se ainda não respondeu ao primeiro.</summary>
        private async Task SendAsync(byte[] command)
        {
            await _sending.WaitAsync().ConfigureAwait(false);
            try
            {
                while (_answered.Wait(0)) { }
                IBuffer data = command.AsBuffer();
                for (var i = 0; i < Attempts; i++)
                {
                    var status = await _command!.WriteValueAsync(data, GattWriteOption.WriteWithoutResponse);
                    if (status == GattCommunicationStatus.Success && await _answered.WaitAsync(AnswerTimeout).ConfigureAwait(false)) return;
                }
            }
            finally
            {
                _sending.Release();
            }
        }

        private void OnReport(GattCharacteristic sender, GattValueChangedEventArgs args)
        {
            if (!JoyCon2Protocol.TryReadReport(side, args.CharacteristicValue.ToArray(), _stick, out var state)) return;
            Volatile.Write(ref _lastAt, Environment.TickCount64);
            _repeats = state == _last ? Math.Min(_repeats + 1, SteadyReports) : _repeats;
            (_last, _released) = (state, false);
            _firstReport.TrySetResult();
            _moved?.Invoke(state);
        }

        private void OnStatus(BluetoothLEDevice device, object? args)
        {
            if (device.ConnectionStatus == BluetoothConnectionStatus.Disconnected) _dropped?.Invoke();
        }
    }
}
