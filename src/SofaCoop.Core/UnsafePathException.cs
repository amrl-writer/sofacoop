namespace SofaCoop.Core;

public sealed class UnsafePathException(string path, string reason)
    : Exception($"Caminho recusado ({reason}): {path}")
{
    public string RejectedPath { get; } = path;
    public string Reason { get; } = reason;
}
