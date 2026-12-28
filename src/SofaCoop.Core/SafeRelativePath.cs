namespace SofaCoop.Core;

/// <summary>
/// Caminho relativo já validado contra tudo que o Windows interpreta de forma especial.
/// É a única forma de um caminho vindo de receita ou de zip chegar ao disco.
/// </summary>
public sealed record SafeRelativePath
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    private SafeRelativePath(string value) => Value = value;

    /// <summary>Caminho com barras normais. Vazio significa a raiz do jogo.</summary>
    public string Value { get; }

    public static SafeRelativePath Root { get; } = new(string.Empty);

    public static SafeRelativePath Parse(string raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var normalized = raw.Replace('\\', '/');
        if (normalized is "." or "./") return Root;
        if (normalized.Length is 0 or > 240) throw Unsafe(raw, "tamanho inválido");
        if (normalized[0] == '/') throw Unsafe(raw, "caminho absoluto ou de rede");

        var trimmed = normalized.EndsWith('/') ? normalized[..^1] : normalized;
        foreach (var segment in trimmed.Split('/')) ValidateSegment(raw, segment);
        return new SafeRelativePath(trimmed);
    }

    public SafeRelativePath Append(string child) =>
        Parse(Value.Length == 0 ? child : $"{Value}/{child}");

    public override string ToString() => Value.Length == 0 ? "." : Value;

    // O Windows ignora maiúsculas; dois caminhos que só diferem nisso são o mesmo arquivo.
    public bool Equals(SafeRelativePath? other) =>
        other is not null && StringComparer.OrdinalIgnoreCase.Equals(Value, other.Value);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    private static void ValidateSegment(string raw, string segment)
    {
        if (segment.Length == 0) throw Unsafe(raw, "segmento vazio");
        if (segment is "." or "..") throw Unsafe(raw, "sai da pasta");
        // Dois-pontos cobre tanto unidade (C:) quanto fluxo alternativo (arquivo.txt:oculto).
        if (segment.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0) throw Unsafe(raw, "caractere proibido");
        if (segment.Any(char.IsControl)) throw Unsafe(raw, "caractere de controle");
        // O Windows remove ponto e espaço finais, então "x.dll." gravaria "x.dll".
        if (segment[^1] is '.' or ' ') throw Unsafe(raw, "termina em ponto ou espaço");
        var stem = segment.Split('.')[0].TrimEnd(' ');
        if (ReservedNames.Contains(stem)) throw Unsafe(raw, "nome reservado do Windows");
    }

    private static UnsafePathException Unsafe(string raw, string reason) => new(raw, reason);
}
