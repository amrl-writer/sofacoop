using System.IO.MemoryMappedFiles;

namespace SofaCoop.Platform.Isolation;

/// <summary>
/// Pedaço de memória que o SofaCoop escreve e uma cópia do jogo lê. O formato é o de feed.h e kbmfeed.h, em
/// third_party/couchlink-hook: mudar um lado exige mudar o outro.
/// </summary>
internal abstract unsafe class SharedFeed : IDisposable
{
    protected const int Connected = 1;
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly byte* _start;
    private bool _disposed;

    protected SharedFeed(string kind, int size)
    {
        Name = $@"Local\sofacoop-{kind}-{Guid.NewGuid():N}";
        // Nasce zerado e com nome que ninguém adivinha. Já existir seria outro programa se passando por este.
        _file = MemoryMappedFile.CreateNew(Name, size);
        _view = _file.CreateViewAccessor(0, size);
        _view.SafeMemoryMappedViewHandle.AcquirePointer(ref _start);
    }

    public string Name { get; }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _view.SafeMemoryMappedViewHandle.ReleasePointer();
        _view.Dispose();
        _file.Dispose();
    }

    protected ref T At<T>(int offset) where T : unmanaged
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return ref *(T*)(_start + offset);
    }
}

/// <summary>Um controle, nas unidades do XInput.</summary>
internal readonly record struct PadReport(ushort Buttons, byte LeftTrigger, byte RightTrigger, short LeftX, short LeftY, short RightX, short RightY);

/// <summary>O único controle que uma cópia enxerga.</summary>
internal sealed class PadFeed : SharedFeed
{
    private const uint Magic = 0x46504C43;
    private PadReport _last;
    private uint _rumbleSeen;

    public PadFeed() : base("pad", 64)
    {
        At<uint>(4) = 1;
        At<uint>(28) = Connected;
        Volatile.Write(ref At<uint>(0), Magic);
    }

    public void Write(PadReport pad)
    {
        At<int>(44) = Environment.TickCount;
        if (pad == _last) return;
        _last = pad;
        // Número ímpar avisa a cópia de que a escrita está no meio.
        Interlocked.Increment(ref At<int>(8));
        At<PadReport>(16) = pad;
        At<uint>(12)++;
        Interlocked.Increment(ref At<int>(8));
    }

    /// <summary>A cópia passa a ver que não há controle.</summary>
    public void Disconnect() => At<uint>(28) = 0;

    /// <returns>Falso quando o jogo não mandou vibração nova.</returns>
    public bool TryReadRumble(out ushort left, out ushort right)
    {
        var sequence = Volatile.Read(ref At<uint>(36));
        (left, right) = (At<ushort>(32), At<ushort>(34));
        if (sequence == _rumbleSeen) return false;
        _rumbleSeen = sequence;
        return true;
    }
}

/// <summary>
/// O teclado e o mouse que uma cópia enxerga. Sem nenhum evento escrito, a cópia fica sem teclado e sem mouse:
/// é assim que ela ignora os do computador.
/// </summary>
internal sealed class KeyboardFeed : SharedFeed
{
    private const uint Magic = 0x4D4B4C43;
    private const int Header = 128;
    private const int Capacity = 1024;
    private const int EventSize = 16;
    private const int HidePointer = 2;

    public KeyboardFeed() : base("kbm", Header + Capacity * EventSize)
    {
        At<uint>(4) = 1;
        At<uint>(8) = Connected | HidePointer;
        At<uint>(16) = Capacity;
        At<uint>(20) = 2;
        Volatile.Write(ref At<uint>(0), Magic);
    }

    /// <summary>Para os testes.</summary>
    internal IReadOnlyList<InputEvent> Written() => [.. Enumerable.Range(0, (int)Math.Min(At<uint>(12), Capacity)).Select(i => At<InputEvent>(Header + i * EventSize))];

    public void Write(in InputEvent input, nint device)
    {
        // Um teclado (0) e um mouse (1).
        At<long>(64 + input.Device * 8) = device;
        var head = At<uint>(12);
        At<InputEvent>(Header + (int)(head % Capacity) * EventSize) = input;
        At<int>(28) = Environment.TickCount;
        Volatile.Write(ref At<uint>(12), head + 1);
    }
}

/// <summary>Um evento de teclado ou mouse, no formato que a cópia lê.</summary>
/// <param name="Kind">1 teclado, 2 mouse.</param>
/// <param name="Code">Tecla, ou botões do mouse que mudaram.</param>
/// <param name="Data">Código físico da tecla, ou quanto a roda girou.</param>
/// <param name="Flags">1 quando a tecla foi solta.</param>
internal readonly record struct InputEvent(byte Kind, byte Device, ushort Code, ushort Data, ushort Flags, int X, int Y)
{
    public const ushort Released = 1;

    public static InputEvent Key(ushort code, ushort scan, ushort flags) => new(1, 0, code, scan, flags, 0, 0);

    public static InputEvent Mouse(ushort buttons, ushort data, int x, int y) => new(2, 1, buttons, data, 0, x, y);
}
