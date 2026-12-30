using System.Runtime.InteropServices;

namespace SofaCoop.Platform.Isolation;

/// <summary>
/// Leva o teclado e o mouse do computador à cópia de quem joga com eles, esteja a janela dela na frente ou não.
/// Só enquanto uma das cópias está na frente: escrever em outro programa não mexe no jogo.
/// </summary>
internal sealed partial class RawKeyboard : IDisposable
{
    private readonly KeyboardFeed _feed;
    private readonly Func<bool> _gameInFront;
    private readonly HeldInput _held = new();
    private readonly Lock _gate = new();
    private readonly Thread _thread;
    private readonly TaskCompletionSource<uint> _ready = new();
    private (int X, int Y)? _absolute;

    public RawKeyboard(KeyboardFeed feed, Func<bool> gameInFront)
    {
        (_feed, _gameInFront) = (feed, gameInFront);
        _thread = new Thread(Listen) { IsBackground = true, Name = "teclado e mouse" };
        _thread.Start();
        _ready.Task.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        PostThreadMessage(_ready.Task.Result, WmQuit, 0, 0);
        _thread.Join();
    }

    /// <summary>Chamar de tempos em tempos: quem troca de janela com uma tecla apertada não pode deixá-la presa no jogo.</summary>
    public void ReleaseIfAway()
    {
        if (_held.IsEmpty || _gameInFront()) return;
        lock (_gate)
            foreach (var input in _held.ReleaseAll()) _feed.Write(input, 0);
    }

    private void Listen()
    {
        nint window = 0;
        try
        {
            // Janela invisível, só para receber mensagens.
            window = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, MessageOnly, 0, 0, 0);
            if (window == 0) throw new System.ComponentModel.Win32Exception();
            RawDevice[] devices = [new(1, 6, InputSink, window), new(1, 2, InputSink, window)];
            if (!RegisterRawInputDevices(devices, devices.Length, Marshal.SizeOf<RawDevice>())) throw new System.ComponentModel.Win32Exception();
            _ready.SetResult(GetCurrentThreadId());
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            if (window != 0) DestroyWindow(window);
            _ready.SetException(ex);
            return;
        }

        while (GetMessage(out var message, 0, 0, 0) > 0)
        {
            if (message.Id == WmInput) Read(message.LParam);
            DispatchMessage(in message);
        }

        RawDevice[] none = [new(1, 6, Remove, 0), new(1, 2, Remove, 0)];
        RegisterRawInputDevices(none, none.Length, Marshal.SizeOf<RawDevice>());
        DestroyWindow(window);
    }

    private unsafe void Read(nint handle)
    {
        const int header = 24;
        var data = stackalloc byte[128];
        var size = 128u;
        if (GetRawInputData(handle, RidInput, data, ref size, header) is uint.MaxValue or 0) return;
        var device = *(nint*)(data + 8);
        var body = data + header;
        InputEvent input;
        if (*(uint*)data == 1)
        {
            var key = *(ushort*)(body + 6);
            // 255 é parte de uma sequência, não uma tecla.
            if (key is 0 or >= 255) return;
            input = InputEvent.Key(key, *(ushort*)body, (ushort)(*(ushort*)(body + 2) & 7));
        }
        else if (*(uint*)data == 0)
        {
            var (x, y) = Move(*(ushort*)body, *(int*)(body + 12), *(int*)(body + 16));
            input = InputEvent.Mouse(*(ushort*)(body + 4), *(ushort*)(body + 6), x, y);
        }
        else return;

        lock (_gate)
        {
            if (!_gameInFront()) return;
            _held.Track(input);
            _feed.Write(input, device);
        }
    }

    /// <summary>Área de trabalho remota e canetas dizem onde o ponteiro está, não quanto andou.</summary>
    private (int X, int Y) Move(ushort flags, int x, int y)
    {
        if ((flags & 1) == 0) return (x, y);
        var area = (flags & 2) == 0 ? (Width: 0, Height: 1) : (Width: 78, Height: 79);
        var now = (X: (int)((long)x * GetSystemMetrics(area.Width) / 65536), Y: (int)((long)y * GetSystemMetrics(area.Height) / 65536));
        var before = _absolute ?? now;
        _absolute = now;
        return (now.X - before.X, now.Y - before.Y);
    }

    private const uint WmQuit = 0x12;
    private const uint WmInput = 0xFF;
    private const uint InputSink = 0x100;
    private const uint Remove = 1;
    private const uint RidInput = 0x10000003;
    private const nint MessageOnly = -3;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct RawDevice(ushort Page, ushort Usage, uint Flags, nint Window);

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateWindowEx(uint extended, string kind, string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint data);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterRawInputDevices([In] RawDevice[] devices, int count, int size);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial uint GetRawInputData(nint input, uint command, byte* data, ref uint size, uint headerSize);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMessage(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint DispatchMessage(in Message message);

    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostThreadMessage(uint thread, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetCurrentThreadId();
}

/// <summary>Lembra o que está apertado, para soltar tudo de uma vez.</summary>
internal sealed class HeldInput
{
    /// <summary>Cada botão do mouse tem um bit para apertar e, logo acima, um para soltar. 4 e 5 dividem um par, com o número em Data.</summary>
    private static readonly ushort[] MouseButtons = [0x0001, 0x0004, 0x0010];
    private const ushort SideDown = 0x0040;
    private readonly Dictionary<(byte Kind, ushort Code, ushort Data), InputEvent> _held = [];

    public bool IsEmpty => _held.Count == 0;

    public void Track(in InputEvent input)
    {
        if (input.Kind == 1)
        {
            var key = (input.Kind, input.Code, input.Data);
            if ((input.Flags & InputEvent.Released) != 0) _held.Remove(key);
            else _held[key] = input with { Flags = (ushort)(input.Flags | InputEvent.Released) };
            return;
        }

        foreach (var down in MouseButtons) Button(input, down, 0);
        Button(input, SideDown, input.Data);
    }

    public IReadOnlyList<InputEvent> ReleaseAll()
    {
        var all = _held.Values.ToList();
        _held.Clear();
        return all;
    }

    private void Button(in InputEvent input, ushort down, ushort data)
    {
        var up = (ushort)(down << 1);
        if ((input.Code & up) != 0) _held.Remove((input.Kind, down, data));
        if ((input.Code & down) != 0) _held[(input.Kind, down, data)] = InputEvent.Mouse(up, data, 0, 0);
    }
}
