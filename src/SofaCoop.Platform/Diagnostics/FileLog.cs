using System.Globalization;

namespace SofaCoop.Platform.Diagnostics;

/// <summary>Registro local. Nunca sai do computador sozinho.</summary>
public sealed class FileLog(string folder, long maxBytes = 1024 * 1024)
{
    private const int KeepOld = 2;
    private readonly Lock _lock = new();

    public string FilePath { get; } = Path.Combine(folder, "sofacoop.log");

    public void Write(string message)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(folder);
                Rotate();
                File.AppendAllText(FilePath, $"{DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {message}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Disco cheio ou pasta bloqueada: ficar sem registro é melhor que derrubar o launcher.
                System.Diagnostics.Trace.WriteLine(ex.Message);
            }
        }
    }

    private void Rotate()
    {
        if (!File.Exists(FilePath) || new FileInfo(FilePath).Length < maxBytes) return;
        for (var i = KeepOld; i > 0; i--)
        {
            var source = i == 1 ? FilePath : $"{FilePath}.{i - 1}";
            if (File.Exists(source)) File.Move(source, $"{FilePath}.{i}", overwrite: true);
        }
    }
}
