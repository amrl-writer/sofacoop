using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Platform.Input;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Platform.Isolation;

/// <summary>
/// Dá a cada cópia só o aparelho do dono dela (ADR 0017 e 0018). O controle, o teclado e o mouse do computador
/// deixam de existir para as cópias: elas só recebem o que o SofaCoop manda.
/// </summary>
internal sealed partial class InputIsolation : IDisposable
{
    private const string ConfigVariable = "COUCHLINK_HOOK_CONFIG";
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(4);
    private readonly Func<IReadOnlyList<PadState>> _readPads;
    private readonly List<Seat> _seats = [];
    private readonly ConcurrentDictionary<uint, bool> _copies = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"sofacoop-{Guid.NewGuid():N}");
    private readonly IReadOnlyList<string> _standIns;
    private readonly HashSet<int> _vibrating = [];
    private RawKeyboard? _keyboard;
    private Thread? _feeding;

    private InputIsolation(Func<IReadOnlyList<PadState>> readPads, IReadOnlyList<string> standIns) => (_readPads, _standIns) = (readPads, standIns);

    /// <summary>O teclado e o mouse de quem joga com eles, se houver alguém.</summary>
    internal KeyboardFeed? Keyboard => _seats.Find(s => s.Device.Slot is null)?.Keyboard;

    private sealed record Seat(PlayerDevice Device, PadFeed Pad, KeyboardFeed Keyboard, NameTyper? Name);

    /// <summary>Prepara as cópias, na ordem dos jogadores. Podem abrir o mesmo executável ou um em cada pasta.</summary>
    /// <returns>Nulo quando não dá para isolar este jogo.</returns>
    public static InputIsolation? TryCreate(IReadOnlyList<GameCopy> copies, Func<IReadOnlyList<PadState>> readPads)
    {
        var standIns = new List<string>();
        var isolation = new InputIsolation(readPads, standIns);
        try
        {
            foreach (var executable in copies.Select(c => c.Executable).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (StandIn.Install(executable) is { } standIn)
                {
                    standIns.Add(standIn);
                    continue;
                }

                isolation.Dispose();
                return null;
            }

            isolation.Prepare(copies);
            return isolation;
        }
        catch
        {
            isolation.Dispose();
            throw;
        }
    }

    /// <summary>Chamar logo depois de abrir a cópia.</summary>
    /// <returns>Nulo quando está isolada; senão, o motivo.</returns>
    public Task<string?> FindProblemAsync(Process copy, TimeSpan timeout)
    {
        _copies[(uint)copy.Id] = true;
        return IsolationCheck.FindProblemAsync(copy, timeout);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _feeding?.Join();
        _keyboard?.Dispose();
        // Fechar o jogo no meio de uma vibração a deixaria ligada.
        foreach (var slot in _vibrating) XInputReader.Vibrate(slot, 0, 0);
        foreach (var seat in _seats)
        {
            seat.Pad.Dispose();
            seat.Keyboard.Dispose();
        }

        _stop.Dispose();
        foreach (var standIn in _standIns) TryDelete(() => File.Delete(standIn));
        if (Directory.Exists(_folder)) TryDelete(() => Directory.Delete(_folder, recursive: true));
    }

    internal static PadReport ToReport(PadState? pad) => pad is null ? default : new(
        (ushort)pad.Buttons, Trigger(pad.LeftTrigger), Trigger(pad.RightTrigger), Axis(pad.StickX), Axis(pad.StickY), Axis(pad.RightX), Axis(pad.RightY));

    private static short Axis(double value) => (short)Math.Clamp(Math.Round(value * 32768), short.MinValue, short.MaxValue);

    private static byte Trigger(double value) => (byte)Math.Clamp(Math.Round(value * 255), 0, 255);

    private void Prepare(IReadOnlyList<GameCopy> copies)
    {
        Directory.CreateDirectory(_folder);
        for (var i = 0; i < copies.Count; i++)
        {
            var letters = new KeyboardFeed();
            var seat = new Seat(copies[i].Device, new PadFeed(), letters, copies[i].Name is { } name ? new NameTyper(name, letters) : null);
            _seats.Add(seat);
            var keyboard = seat.Device.Slot is null;
            var config = Path.Combine(_folder, $"{i + 1}.json");
            File.WriteAllText(config, JsonSerializer.Serialize(new
            {
                cmd = "config",
                config = new
                {
                    xinput = true,
                    feed = seat.Pad.Name,
                    focus = true,
                    kbm_feed = seat.Keyboard.Name,
                    fake_cursor = keyboard,
                    own_pads = Array.Empty<string>(),
                    // Ela lê o teclado do computador na tela que estiver na frente.
                    no_overlay = true,
                },
            }));
            copies[i].Start.Environment[ConfigVariable] = config;
        }

        if (_seats.Find(s => s.Device.Slot is null) is { } owner)
        {
            // Sem isto, o jogo acharia que há um controle parado.
            owner.Pad.Disconnect();
            _keyboard = new RawKeyboard(owner.Keyboard, IsGameInFront);
        }

        _feeding = new Thread(Feed) { IsBackground = true, Name = "controles das cópias", Priority = ThreadPriority.AboveNormal };
        _feeding.Start();
    }

    private void Feed()
    {
        KeepPaceWhenMinimized();
        using var timer = new PreciseTimer(Pace);
        var owners = new SeatPads([.. _seats.Select(s => s.Device.Slot)]);
        while (!_stop.IsCancellationRequested)
        {
            timer.Wait();
            var pads = owners.Match(_readPads());
            // Quem navega no launcher com o controle não está jogando.
            var resting = ProcessInFront() == Environment.ProcessId;
            foreach (var (seat, pad) in _seats.Zip(pads))
            {
                if (seat.Device.Slot is null) continue;
                // Controle que caiu vira parado, e não desligado: o jogo não abre aviso, e volta sozinho quando ele volta.
                seat.Pad.Write(ToReport(resting ? null : pad));
                seat.Name?.Update(resting || pad is null ? PadButtons.None : pad.Buttons, Environment.TickCount64);
                if (pad is { PlayStation: false } && seat.Pad.TryReadRumble(out var left, out var right))
                {
                    XInputReader.Vibrate(pad.Slot, left, right);
                    _vibrating.Add(pad.Slot);
                }
            }

            _keyboard?.ReleaseIfAway();
        }
    }

    private bool IsGameInFront() => _copies.ContainsKey(ProcessInFront());

    private static uint ProcessInFront()
    {
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var process);
        return process;
    }

    private static void TryDelete(Action delete)
    {
        // O Windows ainda segura o arquivo por um instante depois de o jogo fechar.
        for (var i = 0; ; i++)
        {
            try
            {
                delete();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Se a DLL sobrar, não faz nada sozinha, e a próxima abertura do launcher tira.
                if (i == 50) return;
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>O launcher fica minimizado durante o jogo, e o Windows deixaria lento o que ele faz.</summary>
    private static void KeepPaceWhenMinimized()
    {
        var state = new PowerThrottling(1, 1 | 4, 0);
        SetProcessInformation(GetCurrentProcess(), 4, in state, Marshal.SizeOf<PowerThrottling>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PowerThrottling(uint Version, uint Control, uint State);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessInformation(nint process, int kind, in PowerThrottling state, int size);

    /// <summary>O relógio comum do Windows acorda a cada 15 ms: seria atraso no controle.</summary>
    private sealed partial class PreciseTimer : IDisposable
    {
        private const uint HighResolution = 2;
        private const uint AllAccess = 0x1F0003;
        private readonly Microsoft.Win32.SafeHandles.SafeWaitHandle _handle = CreateWaitableTimerEx(0, null, HighResolution, AllAccess);

        public PreciseTimer(TimeSpan pace)
        {
            var due = -pace.Ticks;
            if (_handle.IsInvalid || !SetWaitableTimer(_handle, in due, (int)pace.TotalMilliseconds, 0, 0, false)) throw new Win32Exception();
        }

        public void Wait() => _ = WaitForSingleObject(_handle, 100);

        public void Dispose() => _handle.Dispose();

        [LibraryImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial Microsoft.Win32.SafeHandles.SafeWaitHandle CreateWaitableTimerEx(nint security, string? name, uint flags, uint access);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWaitableTimer(Microsoft.Win32.SafeHandles.SafeWaitHandle timer, in long due, int period, nint routine, nint argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial uint WaitForSingleObject(Microsoft.Win32.SafeHandles.SafeWaitHandle handle, uint milliseconds);
    }
}
