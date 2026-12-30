using System.Globalization;
using System.Text.RegularExpressions;

namespace SofaCoop.Core.Games;

[Flags]
public enum GameTraits
{
    None = 0,

    /// <summary>Tela dividida ou compartilhada, segundo a loja.</summary>
    Local = 1,
    LocalCoop = 2,
    LocalVersus = 4,
    OnlineCoop = 8,
    Free = 16,
    FullPad = 32,
    PartialPad = 64,

    /// <summary>A descrição da loja fala em tela dividida.</summary>
    Split = 128,

    /// <summary>A descrição da loja fala em todos na mesma tela.</summary>
    Together = 256,

    /// <summary>Multijogador, sem a loja falar em coop.</summary>
    Multiplayer = 512,
}

/// <param name="Reviews">Quantidade de análises na Steam. Serve para ordenar.</param>
/// <param name="Positive">Porcentagem de análises positivas.</param>
/// <param name="Cover">Pôster no servidor de imagens da Steam. Nulo se não há.</param>
/// <param name="Hero">Imagem larga no mesmo servidor. Nula se não há.</param>
public sealed record GameEntry(uint AppId, string Name, GameTraits Traits, int Reviews, int Positive, string? Cover = GameEntry.UsualCover, string? Hero = GameEntry.UsualHero)
{
    public const string UsualCover = "library_600x900.jpg";
    public const string UsualHero = "library_hero.jpg";

    public bool Has(GameTraits trait) => (Traits & trait) != 0;
}

/// <summary>Lê catalog/games.tsv, gerado por tools/coletar-catalogo.py.</summary>
public static partial class GameList
{
    public static IReadOnlyList<GameEntry> Read(TextReader reader)
    {
        var games = new List<GameEntry>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split('\t');
            if (parts.Length != 7) throw new FormatException($"linha fora do formato: {line}");
            games.Add(new GameEntry(
                uint.Parse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture),
                parts[4],
                parts[1].Aggregate(GameTraits.None, (all, letter) => all | Trait(letter)),
                int.Parse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture),
                int.Parse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture),
                Image(parts[5], GameEntry.UsualCover),
                Image(parts[6], GameEntry.UsualHero)));
        }

        return games;
    }

    /// <summary>Vazio é o nome de sempre; "-" é jogo sem imagem. O nome vira endereço e arquivo, então só passa o formato conhecido.</summary>
    private static string? Image(string text, string usual) =>
        text.Length == 0 ? usual : text == "-" ? null : ImageName().IsMatch(text) ? text : throw new FormatException($"nome de imagem inválido: {text}");

    [GeneratedRegex(@"^([0-9a-f]{40}/)?[A-Za-z0-9_-]+\.(jpg|png)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ImageName();

    private static GameTraits Trait(char letter) => letter switch
    {
        's' => GameTraits.Local,
        'c' => GameTraits.LocalCoop,
        'v' => GameTraits.LocalVersus,
        'o' => GameTraits.OnlineCoop,
        'f' => GameTraits.Free,
        'p' => GameTraits.FullPad,
        'q' => GameTraits.PartialPad,
        'd' => GameTraits.Split,
        'm' => GameTraits.Together,
        'u' => GameTraits.Multiplayer,
        _ => throw new FormatException($"marca desconhecida: {letter}"),
    };
}
