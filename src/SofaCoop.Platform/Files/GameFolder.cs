using SofaCoop.Core;
using SofaCoop.Core.Planning;

namespace SofaCoop.Platform.Files;

public sealed class UnsafeLinkException(string path)
    : Exception($"Há um link simbólico ou junction no caminho: {path}")
{
    public string LinkPath { get; } = path;
}

/// <summary>Pasta do jogo. Transforma caminho relativo em absoluto e recusa qualquer desvio por link.</summary>
public sealed class GameFolder : IGameFiles
{
    public GameFolder(string root)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (!Directory.Exists(Root)) throw new DirectoryNotFoundException(Root);
        if (Path.GetPathRoot(Root) == Path.GetFullPath(root)) throw new UnsafePathException(root, "a raiz de um disco não é uma pasta de jogo");
    }

    public string Root { get; }

    public string Resolve(SafeRelativePath path)
    {
        if (path == SafeRelativePath.Root) return Root;
        var full = Path.GetFullPath(Path.Combine(Root, path.Value));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new UnsafePathException(path.Value, "fora da pasta do jogo");

        var current = Root;
        foreach (var segment in path.Value.Split('/'))
        {
            current = Path.Combine(current, segment);
            if (IsLink(current)) throw new UnsafeLinkException(current);
        }

        return full;
    }

    public bool FileExists(SafeRelativePath path) => File.Exists(Resolve(path));

    public bool DirectoryExists(SafeRelativePath path) => Directory.Exists(Resolve(path));

    public byte[] ReadAllBytes(SafeRelativePath path) => File.ReadAllBytes(Resolve(path));

    internal static bool IsLink(string path)
    {
        // GetAttributes enxerga também link quebrado, que File.Exists esconde.
        try
        {
            return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint) && new FileInfo(path).LinkTarget is not null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }
}
