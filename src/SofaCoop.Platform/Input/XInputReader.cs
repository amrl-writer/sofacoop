using System.Runtime.InteropServices;
using SofaCoop.Core;

namespace SofaCoop.Platform.Input;

public sealed partial class XInputReader
{
    private const int Slots = 4;
    private const long RetryMilliseconds = 1000;
    private readonly long[] _retryAt = new long[Slots];

    public IReadOnlyList<PadState> Read()
    {
        var pads = new List<PadState>(Slots);
        for (var slot = 0; slot < Slots; slot++)
        {
            // Perguntar por controle desconectado é lento; uma vez por segundo basta.
            if (Environment.TickCount64 < _retryAt[slot]) continue;
            if (XInputGetState((uint)slot, out var state) == 0)
                pads.Add(new PadState(slot, (PadButtons)state.Buttons, state.LeftX / 32768.0, state.LeftY / 32768.0));
            else _retryAt[slot] = Environment.TickCount64 + RetryMilliseconds;
        }

        return pads;
    }

    /// <summary>Lento com controles desligados: não é para toda hora.</summary>
    internal static HashSet<int> Connected() => [.. Enumerable.Range(0, Slots).Where(slot => XInputGetState((uint)slot, out _) == 0)];

    [LibraryImport("xinput1_4.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint XInputGetState(uint index, out XInputState state);

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LeftX;
        public short LeftY;
        public short RightX;
        public short RightY;
    }
}
