namespace SofaCoop.Platform.Files;

/// <summary>
/// Toda escrita da instalação passa por aqui, para os testes poderem interrompê-la
/// em qualquer ponto, como numa queda de energia.
/// </summary>
public interface IDisk
{
    void CreateDirectory(string path);

    /// <summary>Grava um arquivo novo e só volta depois de o conteúdo estar no disco.</summary>
    void Write(string path, Stream content);

    /// <summary>Como <see cref="Write"/>, mantendo data e atributos do original.</summary>
    void Copy(string source, string destination);

    /// <summary>Troca o destino de uma vez: ou fica o antigo inteiro, ou o novo inteiro.</summary>
    void MoveReplace(string source, string destination);

    /// <summary>Como <see cref="MoveReplace"/>, mas falha se o destino já existe.</summary>
    void MoveNew(string source, string destination);

    void MoveDirectory(string source, string destination);

    void DeleteFile(string path);

    void DeleteEmptyDirectory(string path);
}

public sealed class WindowsDisk : IDisk
{
    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void Write(string path, Stream content)
    {
        using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        content.CopyTo(output);
        output.Flush(flushToDisk: true);
    }

    public void Copy(string source, string destination)
    {
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read)) Write(destination, input);
        File.SetLastWriteTimeUtc(destination, File.GetLastWriteTimeUtc(source));
        File.SetAttributes(destination, File.GetAttributes(source));
    }

    public void MoveReplace(string source, string destination)
    {
        ClearReadOnly(destination);
        File.Move(source, destination, overwrite: true);
    }

    public void MoveNew(string source, string destination) => File.Move(source, destination, overwrite: false);

    public void MoveDirectory(string source, string destination)
    {
        // O Windows recusa enquanto o antivírus lê um arquivo recém-gravado lá dentro. Passa em instantes.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (Exception ex) when (attempt < 20 && (ex is IOException or UnauthorizedAccessException) && Directory.Exists(source) && !Directory.Exists(destination))
            {
                Thread.Sleep(100);
            }
        }
    }

    public void DeleteFile(string path)
    {
        ClearReadOnly(path);
        File.Delete(path);
    }

    public void DeleteEmptyDirectory(string path) => Directory.Delete(path, recursive: false);

    private static void ClearReadOnly(string path)
    {
        if (!File.Exists(path)) return;
        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
    }
}
