using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SofaCoop.Core.Install;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Install;

public enum PendingKind
{
    Install,
    Uninstall,
}

public sealed record PendingOperation(PendingKind Kind, RestoreMode Mode, InstallRecord Record);

/// <summary>Estado de um jogo, sempre fora da pasta do jogo.</summary>
public sealed class StateStore(string root, string gameFolder, IDisk disk)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public string Folder { get; } = Path.Combine(root, KeyFor(gameFolder));
    public string BackupFolder => Path.Combine(Folder, "backup");
    public string StagingFolder => Path.Combine(Folder, "staging");
    public string SavesFolder => Path.Combine(Folder, "saves");
    public string SetAsideFolder => Path.Combine(Folder, "guardados");
    private string JournalPath => Path.Combine(Folder, "journal.json");
    private string LastSwapPath => Path.Combine(Folder, "ultima-troca.json");
    private string RestorePath => Path.Combine(Folder, "voltar-save.json");
    private string SessionPath => Path.Combine(Folder, "partida.json");
    private string InstalledPath => Path.Combine(Folder, "installed.json");

    public InstallRecord? ReadInstalled() => Read<InstallRecord>(InstalledPath);

    public PendingOperation? ReadPending() => Read<PendingOperation>(JournalPath);

    public void WritePending(PendingOperation pending) => Write(JournalPath, pending);

    public void WriteInstalled(InstallRecord record) => Write(InstalledPath, record);

    /// <summary>Registro ilegível vale como nenhum: travar o jogo por causa dele não protege save algum.</summary>
    public PlaySession? ReadSession() => ReadOrNull(SessionPath);

    /// <summary>Uma troca de save que começou e ainda não terminou.</summary>
    public PlaySession? ReadRestore() => ReadOrNull(RestorePath);

    private static PlaySession? ReadOrNull(string path)
    {
        try
        {
            return Read<PlaySession>(path);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Quando a pessoa trocou de save pela última vez.</summary>
    public PlaySession? ReadLastSwap() => ReadOrNull(LastSwapPath);

    public void WriteLastSwap(PlaySession when) => Write(LastSwapPath, when);

    public void WriteRestore(PlaySession copy) => Write(RestorePath, copy);

    public void DeleteRestore() => DeleteIfExists(RestorePath);

    public void WriteSession(PlaySession session) => Write(SessionPath, session);

    public void DeleteSession() => DeleteIfExists(SessionPath);

    public void DeletePending() => DeleteIfExists(JournalPath);

    public void DeleteInstalled() => DeleteIfExists(InstalledPath);

    public void ClearFolder(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.GetFiles(folder)) disk.DeleteFile(file);
        disk.DeleteEmptyDirectory(folder);
    }

    /// <summary>Impede duas janelas do launcher de mexerem no mesmo jogo.</summary>
    public IDisposable Lock()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            return new FileStream(Path.Combine(Folder, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException ex)
        {
            throw new InstallException(InstallFailure.Busy, inner: ex);
        }
    }

    private static T? Read<T>(string path) where T : class =>
        File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllBytes(path), Json) : null;

    private void Write<T>(string path, T value)
    {
        var temporary = path + ".tmp";
        using (var content = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(value, Json))) disk.Write(temporary, content);
        disk.MoveReplace(temporary, path);
    }

    private void DeleteIfExists(string path)
    {
        if (File.Exists(path)) disk.DeleteFile(path);
    }

    private static string KeyFor(string gameFolder)
    {
        var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameFolder)).ToUpperInvariant();
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))[..16];
    }
}
