using System.Globalization;
using System.Text;

namespace SofaCoop.Core.Games;

/// <summary>Busca por nome em memória: ignora acento, maiúscula e pontuação, e tolera um erro de digitação.</summary>
public sealed class GameSearch<T>
{
    private const int MinFuzzyLength = 4;
    private readonly Item[] _items;

    /// <param name="items">O que buscar.</param>
    /// <param name="name">Nome de cada item.</param>
    /// <param name="weight">Popularidade. Desempata e ordena a lista sem busca.</param>
    public GameSearch(IEnumerable<T> items, Func<T, string> name, Func<T, double> weight) =>
        _items = items.Select(i => new Item(i, Normalize(name(i)), weight(i))).OrderByDescending(i => i.Weight).ToArray();

    /// <returns>Os melhores resultados e quantos existem ao todo.</returns>
    public (IReadOnlyList<T> Best, int Total) Find(string query, int limit, Func<T, bool>? filter = null)
    {
        var text = Normalize(query);
        var pool = filter is null ? _items : _items.Where(i => filter(i.Value)).ToArray();
        if (text.Length == 0) return (pool.Take(limit).Select(i => i.Value).ToList(), pool.Length);

        var words = text.Split(' ');
        var found = Rank(pool, item => Score(item, text, words));
        // Só gasta com erro de digitação quando a busca exata não acha nada.
        if (found.Count == 0) found = Rank(pool, item => words.All(w => item.Words.Any(x => IsClose(w, x))) ? 1 : 0);
        return (found.Take(limit).Select(f => f.Value).ToList(), found.Count);
    }

    /// <summary>Minúsculas sem acento; o que não é letra nem número vira um espaço só.</summary>
    internal static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c is '\'' or '’' or '.' or '™' or '®') continue;
            if (char.IsLetterOrDigit(c)) result.Append(char.ToLowerInvariant(c));
            else if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
        }

        return result.ToString().TrimEnd();
    }

    private static List<Item> Rank(Item[] pool, Func<Item, int> score) => pool
        .Select(item => (Item: item, Score: score(item)))
        .Where(x => x.Score > 0)
        .OrderByDescending(x => x.Score)
        .ThenByDescending(x => x.Item.Weight)
        .Select(x => x.Item)
        .ToList();

    private static int Score(Item item, string text, string[] words)
    {
        if (item.Text == text || item.Compact == text) return 5;
        // "darksouls" também é o começo de "dark souls iii".
        if (item.Text.StartsWith(text, StringComparison.Ordinal) || item.Compact.StartsWith(text, StringComparison.Ordinal)) return 4;
        if (words.All(w => item.Words.Any(x => x.StartsWith(w, StringComparison.Ordinal)))) return 3;
        if (item.Initials.Length > 2 && item.Initials == text) return 2;
        return words.All(w => item.Text.Contains(w, StringComparison.Ordinal)) || item.Compact.Contains(text, StringComparison.Ordinal) ? 1 : 0;
    }

    /// <summary>Até uma letra trocada, faltando, sobrando ou invertida com a vizinha.</summary>
    private static bool IsClose(string typed, string word)
    {
        if (word.StartsWith(typed, StringComparison.Ordinal)) return true;
        if (typed.Length < MinFuzzyLength || Math.Abs(typed.Length - word.Length) > 1) return false;
        var start = 0;
        while (start < typed.Length && start < word.Length && typed[start] == word[start]) start++;
        var a = typed.AsSpan(start);
        var b = word.AsSpan(start);
        if (a.Length > b.Length) return a[1..].SequenceEqual(b);
        if (a.Length < b.Length) return b[1..].SequenceEqual(a);
        return a.IsEmpty || a[1..].SequenceEqual(b[1..]) || (a.Length > 1 && a[0] == b[1] && a[1] == b[0] && a[2..].SequenceEqual(b[2..]));
    }

    private sealed class Item(T value, string text, double weight)
    {
        public T Value { get; } = value;
        public string Text { get; } = text;
        public double Weight { get; } = weight;
        public string[] Words { get; } = text.Split(' ');
        public string Compact { get; } = text.Replace(" ", "", StringComparison.Ordinal);
        public string Initials { get; } = string.Concat(text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0]));
    }
}
