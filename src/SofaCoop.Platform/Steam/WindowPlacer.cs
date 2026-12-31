using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SofaCoop.Core.Launch;

namespace SofaCoop.Platform.Steam;

/// <summary>Põe a janela de cada cópia no pedaço da pessoa, sem borda, para o jogo que não sabe fazer isso sozinho.</summary>
internal static partial class WindowPlacer
{
    private const int StyleIndex = -16;
    private const uint Border = 0x00CF0000;
    private const uint Popup = 0x80000000;
    private const uint NoZOrder = 4;
    private const uint NoActivate = 0x10;
    private const uint FrameChanged = 0x20;
    private const uint Async = 0x4000;
    private const uint AbortIfHung = 2;

    /// <summary>Chamar várias vezes enquanto o jogo abre: ele ainda muda o próprio tamanho.</summary>
    /// <returns>A janela, ou zero enquanto ela não existe.</returns>
    public static nint Place(Process copy, ScreenArea area)
    {
        nint window;
        try
        {
            copy.Refresh();
            window = copy.MainWindowHandle;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return 0;
        }

        if (window == 0 || !GetWindowRect(window, out var now)) return 0;
        // Mudar o estilo espera a janela responder, sem prazo. Jogo travado ao abrir prenderia o launcher.
        if (SendMessageTimeout(window, 0, 0, 0, AbortIfHung, 200, out _) == 0) return 0;
        var style = (uint)GetWindowLong(window, StyleIndex);
        var bare = (style & ~Border) | Popup;
        if (style == bare && now == new Rect(area.X, area.Y, area.X + area.Width, area.Y + area.Height)) return window;
        if (style != bare) _ = SetWindowLong(window, StyleIndex, (int)bare);
        SetWindowPos(window, 0, area.X, area.Y, area.Width, area.Height, NoZOrder | NoActivate | FrameChanged | Async);
        return window;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Rect(int Left, int Top, int Right, int Bottom);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SendMessageTimeout(nint window, uint message, nint w, nint l, uint flags, uint milliseconds, out nint result);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetWindowLong(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SetWindowLong(nint window, int index, int value);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}

/// <summary>Fundo preto atrás das cópias. Sem ele, a área de trabalho aparece nas sobras da imagem.</summary>
internal sealed partial class Backdrop : IDisposable
{
    private const uint NoActivate = 0x08000000;
    private const uint ToolWindow = 0x80;
    private const uint Popup = 0x80000000;
    private const uint DoNotActivate = 0x10;
    private const uint Reveal = 0x40;
    private const uint BlackRectangle = 4;
    private const uint Quit = 0x12;
    private readonly TaskCompletionSource<uint> _ready = new();
    private readonly Thread _thread;

    /// <param name="area">O que cobrir.</param>
    /// <param name="above">A janela que fica logo na frente dele.</param>
    public Backdrop(ScreenArea area, nint above)
    {
        _thread = new Thread(() => Show(area, above)) { IsBackground = true, Name = "fundo das cópias" };
        _thread.Start();
        _ready.Task.Wait();
    }

    /// <summary>O menor retângulo que contém todos.</summary>
    public static ScreenArea Around(IReadOnlyList<ScreenArea> areas)
    {
        var (left, top) = (areas.Min(a => a.X), areas.Min(a => a.Y));
        return new(left, top, areas.Max(a => a.X + a.Width) - left, areas.Max(a => a.Y + a.Height) - top);
    }

    public void Dispose()
    {
        PostThreadMessage(_ready.Task.Result, Quit, 0, 0);
        _thread.Join();
    }

    private void Show(ScreenArea area, nint above)
    {
        var window = CreateWindowEx(NoActivate | ToolWindow, "STATIC", null, Popup | BlackRectangle, area.X, area.Y, area.Width, area.Height, 0, 0, 0, 0);
        if (window != 0) WindowPlacer.SetWindowPos(window, above, area.X, area.Y, area.Width, area.Height, DoNotActivate | Reveal);
        _ready.SetResult(GetCurrentThreadId());
        while (GetMessage(out var message, 0, 0, 0) > 0) DispatchMessage(in message);
        if (window != 0) DestroyWindow(window);
    }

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

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateWindowEx(uint extended, string kind, string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint data);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetMessage(out Message message, nint window, uint first, uint last);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint DispatchMessage(in Message message);

    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostThreadMessage(uint thread, uint message, nint w, nint l);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial uint GetCurrentThreadId();
}
