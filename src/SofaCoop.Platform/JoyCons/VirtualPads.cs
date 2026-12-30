using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SofaCoop.Core.JoyCons;
using SofaCoop.Platform.Input;

namespace SofaCoop.Platform.JoyCons;

/// <summary>
/// Cria controles de Xbox pelo ViGEmBus, que fica no Windows. Fala direto com ele, sem outra biblioteca.
/// Se o SofaCoop fechar de qualquer jeito, o Windows retira os controles sozinho.
/// </summary>
public sealed partial class VirtualPads : IVirtualPads
{
    private const long CheckMilliseconds = 1000;
    private const int LastSerial = 64;

    /// <summary>O Windows continua listando por um instante o controle que saiu.</summary>
    private const int LingerMilliseconds = 3000;
    private readonly HashSet<int> _slots = [];
    private static readonly Guid Bus = new("96E42B22-F5E9-42F8-B043-ED0F932F014F");
    private bool _installed;
    private long _checkAt;
    private int _plugged;

    public bool Installed
    {
        get
        {
            if (Environment.TickCount64 >= _checkAt)
            {
                _installed = HidDevice.List(Bus).Count > 0;
                _checkAt = Environment.TickCount64 + CheckMilliseconds;
            }

            return _installed;
        }
    }

    /// <summary>Quantos estão no Windows agora.</summary>
    public int Plugged => Volatile.Read(ref _plugged);

    public IVirtualPad Plug()
    {
        var path = HidDevice.List(Bus).FirstOrDefault() ?? throw new IOException("o ViGEmBus não está instalado");
        var bus = HidDevice.Open(path, write: true, overlapped: false);
        // Conta antes: quem lê controles não pode ver este sem saber de quem é.
        Interlocked.Increment(ref _plugged);
        var before = XInputReader.Connected();
        try
        {
            if (bus.IsInvalid) throw new IOException("o ViGEmBus não respondeu", new Win32Exception(Marshal.GetLastPInvokeError()));
            Call(bus, CheckVersion, [8, 1]);
            // Outro programa pode estar usando os primeiros números.
            for (uint serial = 1; ; serial++)
            {
                if (TryCall(bus, PlugIn, [16, serial, Xbox360, 0x028E_045E])) return new Pad(this, bus, serial, before);
                if (serial == LastSerial) throw new IOException("o ViGEmBus recusou o controle", new Win32Exception(Marshal.GetLastPInvokeError()));
            }
        }
        catch
        {
            Interlocked.Decrement(ref _plugged);
            bus.Dispose();
            throw;
        }
    }

    internal static uint[] Report(uint serial, GamepadState state)
    {
        static uint Axes(double x, double y) => (ushort)(short)Math.Round(Math.Clamp(x, -1, 1) * short.MaxValue) | ((uint)(ushort)(short)Math.Round(Math.Clamp(y, -1, 1) * short.MaxValue) << 16);
        var buttons = (ushort)state.Buttons | (state.LeftTrigger ? 0x00FF0000u : 0) | (state.RightTrigger ? 0xFF000000u : 0);
        return [20, serial, buttons, Axes(state.LeftX, state.LeftY), Axes(state.RightX, state.RightY)];
    }

    private const uint Xbox360 = 0;
    private const uint PlugIn = (0x2A << 16) | (2 << 14) | (0x801 << 2);
    private const uint Unplug = (0x2A << 16) | (2 << 14) | (0x802 << 2);
    private const uint CheckVersion = (0x2A << 16) | (2 << 14) | (0x803 << 2);
    private const uint Submit = (0x2A << 16) | (2 << 14) | (0xA02 << 2);
    private const uint GetSlot = (0x2A << 16) | (3 << 14) | (0xA07 << 2);

    private static void Call(SafeFileHandle bus, uint code, uint[] data)
    {
        if (!TryCall(bus, code, data)) throw new IOException("o ViGEmBus parou de responder", new Win32Exception(Marshal.GetLastPInvokeError()));
    }

    private static bool TryCall(SafeFileHandle bus, uint code, uint[] data) => DeviceIoControl(bus, code, data, data.Length * 4, data, code == GetSlot ? data.Length * 4 : 0, out _, 0);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint code, uint[] input, int inputLength, [In, Out] uint[] output, int outputLength, out int returned, nint overlapped);

    private sealed class Pad(VirtualPads owner, SafeFileHandle bus, uint serial, IReadOnlySet<int> before) : IVirtualPad
    {
        private const long SlotMilliseconds = 250;

        /// <summary>O Windows leva um instante para montar um controle novo, e recusa tudo até lá.</summary>
        private const long SettleMilliseconds = 10_000;
        private readonly long _settledAt = Environment.TickCount64 + SettleMilliseconds;
        private const int AccessDenied = 5;
        private const int InvalidHandle = 6;
        private const int NoSuchDevice = 55;
        private const int NotConnected = 1167;
        private int? _slot;
        private long _slotAt;
        private bool _gone;

        public int? Slot
        {
            get
            {
                if (_slot is not null || _gone || Environment.TickCount64 < _slotAt) return _slot;
                _slotAt = Environment.TickCount64 + SlotMilliseconds;
                uint[] data = [12, serial, uint.MaxValue];
                var told = TryCall(bus, GetSlot, data) && data[2] < 4;
                lock (owner._slots)
                {
                    // Se o componente não disser o número, é o que apareceu depois deste entrar.
                    _slot = told ? (int)data[2] : XInputReader.Connected().Where(s => !before.Contains(s) && !owner._slots.Contains(s)).Order().Cast<int?>().FirstOrDefault();
                    if (_slot is { } slot) owner._slots.Add(slot);
                }

                return _slot;
            }
        }

        public bool Send(GamepadState state)
        {
            if (TryCall(bus, Submit, Report(serial, state))) return true;
            var error = Marshal.GetLastPInvokeError();
            // Recusa passageira é comum, como quando o jogo ainda não leu o estado anterior.
            return Environment.TickCount64 < _settledAt || error is not (AccessDenied or InvalidHandle or NoSuchDevice or NotConnected) ? false
                : throw new IOException("o controle criado não existe mais", new Win32Exception(error));
        }

        public void Dispose()
        {
            if (_gone) return;
            _gone = true;
            TryCall(bus, Unplug, [8, serial]);
            bus.Dispose();
            if (_slot is { } slot)
                lock (owner._slots) owner._slots.Remove(slot);
            _ = Task.Delay(LingerMilliseconds).ContinueWith(_ => Interlocked.Decrement(ref owner._plugged), TaskScheduler.Default);
        }
    }
}
