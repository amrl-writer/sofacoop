using System.Runtime.InteropServices;

namespace SofaCoop.Platform.Steam;

/// <summary>Fotografa só a janela de uma cópia, reduzida e em cinza. Nada vai para o disco.</summary>
internal static partial class WindowCamera
{
    public const int Width = 80;
    public const int Height = 45;
    private const uint RenderFullContent = 2;
    private const int MaxSide = 16384;

    /// <summary>Janela travada não responde: quem chama não espera por ela.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <exception cref="TimeoutException">Travou. Insistir prenderia mais uma tarefa a cada foto.</exception>
    public static async Task<byte[]?> LookAsync(nint window)
    {
        return await Task.Run(() => Look(window)).WaitAsync(Patience).ConfigureAwait(false);
    }

    private static unsafe byte[]? Look(nint window)
    {
        if (window == 0 || IsIconic(window) || !GetWindowRect(window, out var rect)) return null;
        var (width, height) = (rect.Right - rect.Left, rect.Bottom - rect.Top);
        if (width is < Width or > MaxSide || height is < Height or > MaxSide) return null;
        var device = CreateCompatibleDC(0);
        if (device == 0) return null;
        // Altura negativa: a primeira linha é a de cima.
        var header = new BitmapHeader { Size = (uint)sizeof(BitmapHeader), Width = width, Height = -height, Planes = 1, Bits = 32 };
        var bitmap = CreateDIBSection(device, in header, 0, out var pixels, 0, 0);
        try
        {
            if (bitmap == 0) return null;
            var old = SelectObject(device, bitmap);
            var drawn = PrintWindow(window, device, RenderFullContent);
            GdiFlush();
            SelectObject(device, old);
            return drawn ? Shrink(new ReadOnlySpan<byte>((void*)pixels, width * height * 4), width, height) : null;
        }
        finally
        {
            if (bitmap != 0) DeleteObject(bitmap);
            DeleteDC(device);
        }
    }

    /// <summary>Média de cada bloco. Quatro bytes por ponto: azul, verde, vermelho e nada.</summary>
    internal static byte[] Shrink(ReadOnlySpan<byte> pixels, int width, int height)
    {
        var small = new byte[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            var (top, bottom) = (y * height / Height, (y + 1) * height / Height);
            for (var x = 0; x < Width; x++)
            {
                var (left, right) = (x * width / Width, (x + 1) * width / Width);
                long sum = 0;
                for (var row = top; row < bottom; row++)
                {
                    for (var i = ((row * width) + left) * 4; i < ((row * width) + right) * 4; i += 4) sum += (pixels[i] * 29) + (pixels[i + 1] * 150) + (pixels[i + 2] * 77);
                }

                small[(y * Width) + x] = (byte)(sum / 256 / ((bottom - top) * (right - left)));
            }
        }

        return small;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Rect(int Left, int Top, int Right, int Bottom);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort Bits;
        public uint Compression;
        public uint ImageSize;
        public int DotsX;
        public int DotsY;
        public uint Colors;
        public uint Important;
    }

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PrintWindow(nint window, nint device, uint flags);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateCompatibleDC(nint device);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint CreateDIBSection(nint device, in BitmapHeader header, uint usage, out nint pixels, nint section, uint offset);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SelectObject(nint device, nint item);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint item);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(nint device);

    [LibraryImport("gdi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GdiFlush();
}
