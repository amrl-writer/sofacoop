using System.Text;

namespace SofaCoop.Core.Steam;

/// <summary>Nó do formato de texto da Steam (VDF): ou tem valor, ou tem filhos.</summary>
public sealed class VdfNode
{
    private readonly Dictionary<string, VdfNode> _children = new(StringComparer.OrdinalIgnoreCase);

    public string? Value { get; private init; }

    public IReadOnlyDictionary<string, VdfNode> Children => _children;

    public VdfNode? this[string key] => _children.GetValueOrDefault(key);

    /// <exception cref="FormatException">Texto cortado ou malformado.</exception>
    public static VdfNode Parse(string text)
    {
        var position = 0;
        return ParseChildren(text, ref position, 0);
    }

    private static VdfNode ParseChildren(string text, ref int position, int depth)
    {
        if (depth > 32) throw new FormatException("VDF fundo demais");
        var node = new VdfNode();
        while (true)
        {
            SkipBlank(text, ref position);
            if (position == text.Length) return depth == 0 ? node : throw new FormatException("VDF cortado");
            if (text[position] == '}')
            {
                if (depth == 0) throw new FormatException("VDF com chave sobrando");
                position++;
                return node;
            }

            var key = ReadToken(text, ref position);
            SkipBlank(text, ref position);
            if (position == text.Length) throw new FormatException("VDF cortado");
            if (text[position] == '{')
            {
                position++;
                node._children[key] = ParseChildren(text, ref position, depth + 1);
            }
            else node._children[key] = new VdfNode { Value = ReadToken(text, ref position) };
        }
    }

    private static string ReadToken(string text, ref int position)
    {
        if (text[position] != '"') throw new FormatException("VDF sem aspas");
        var result = new StringBuilder();
        for (position++; position < text.Length; position++)
        {
            var c = text[position];
            if (c == '"')
            {
                position++;
                return result.ToString();
            }

            if (c == '\\' && position + 1 < text.Length)
            {
                c = text[++position] switch { 'n' => '\n', 't' => '\t', var other => other };
            }

            result.Append(c);
        }

        throw new FormatException("VDF cortado");
    }

    private static void SkipBlank(string text, ref int position)
    {
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position])) position++;
            else if (text.AsSpan(position).StartsWith("//"))
                while (position < text.Length && text[position] != '\n') position++;
            else return;
        }
    }
}
