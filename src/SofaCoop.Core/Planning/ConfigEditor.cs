using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SofaCoop.Core.Planning;

/// <summary>Muda um valor e preserva o resto do arquivo. Falha com <see cref="FormatException"/>.</summary>
public static class ConfigEditor
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Decode(byte[] content)
    {
        try
        {
            return StrictUtf8.GetString(HasBom(content) ? content.AsSpan(3) : content);
        }
        catch (DecoderFallbackException ex)
        {
            throw new FormatException("não é um texto UTF-8", ex);
        }
    }

    public static byte[] Encode(string text, byte[] original) =>
        HasBom(original) ? [.. Bom, .. StrictUtf8.GetBytes(text)] : StrictUtf8.GetBytes(text);

    public static string SetIni(string text, string section, string key, string value)
    {
        var newline = text.Contains('\n', StringComparison.Ordinal) && !text.Contains("\r\n", StringComparison.Ordinal) ? "\n" : "\r\n";
        var lines = text.Length == 0 ? [] : text.ReplaceLineEndings("\n").Split('\n').ToList();
        var line = $"{key} = {value}";

        var header = section.Length == 0 ? -1 : lines.FindIndex(l => IsSection(l) && SectionName(l).Equals(section, StringComparison.OrdinalIgnoreCase));
        if (section.Length > 0 && header < 0)
        {
            while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
            if (lines.Count > 0) lines.Add(string.Empty);
            lines.AddRange([$"[{section}]", line, string.Empty]);
            return string.Join(newline, lines);
        }

        var end = lines.FindIndex(header + 1, IsSection);
        if (end < 0) end = lines.Count;
        for (var i = header + 1; i < end; i++)
        {
            var equals = lines[i].IndexOf('=', StringComparison.Ordinal);
            if (equals <= 0 || !lines[i][..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
            lines[i] = line;
            return string.Join(newline, lines);
        }

        while (end > header + 1 && lines[end - 1].Length == 0) end--;
        lines.Insert(end, line);
        if (end == lines.Count - 1) lines.Add(string.Empty);
        return string.Join(newline, lines);
    }

    /// <returns>Nulo se a seção ou a chave não existir.</returns>
    public static string? GetIni(string text, string section, string key)
    {
        var inside = false;
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var equals = line.IndexOf('=', StringComparison.Ordinal);
            if (IsSection(line)) inside = SectionName(line).Equals(section, StringComparison.OrdinalIgnoreCase);
            else if (inside && equals > 0 && line[..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return line[(equals + 1)..].Trim();
        }

        return null;
    }

    public static string SetJson(string text, IReadOnlyList<string> path, JsonElement value)
    {
        JsonObject root;
        try
        {
            root = string.IsNullOrWhiteSpace(text)
                ? new JsonObject()
                : JsonNode.Parse(text) as JsonObject ?? throw new FormatException("a raiz não é um objeto");
        }
        catch (JsonException ex)
        {
            throw new FormatException("JSON inválido", ex);
        }

        var node = root;
        foreach (var name in path.SkipLast(1))
        {
            if (node[name] is null) node[name] = new JsonObject();
            node = node[name] as JsonObject ?? throw new FormatException($"{name} não é um objeto");
        }

        node[path[^1]] = JsonValue.Create(value);
        return root.ToJsonString(Indented);
    }

    private static bool HasBom(byte[] content) => content.AsSpan().StartsWith(Bom);

    private static bool IsSection(string line) => line.TrimStart().StartsWith('[') && line.TrimEnd().EndsWith(']');

    private static string SectionName(string line) => line.Trim()[1..^1].Trim();
}
