namespace SofaCoop.Core.Launch;

public enum SelfTestEnd
{
    Passed,

    /// <summary>O controle de um mexeu na tela do outro.</summary>
    Leaked,

    /// <summary>O mod não carregou ou reprovou no próprio teste.</summary>
    ModFailed,

    /// <summary>Não deu para saber: a tela não respondeu ou não parou quieta.</summary>
    Unclear,

    /// <summary>O jogo da Steam, que o teste não devia tocar, mudou.</summary>
    GameChanged,
}

/// <param name="Player">Quem apertou, a partir de zero.</param>
/// <param name="Idle">Quanto cada tela mudou sozinha, logo antes.</param>
/// <param name="Changed">Quanto cada tela mudou com o botão.</param>
public sealed record TestPress(int Player, IReadOnlyList<int> Idle, IReadOnlyList<int> Changed);

/// <summary>Compara imagens reduzidas das telas e decide se cada controle só mexe na tela do dono.</summary>
public static class ScreenJudge
{
    /// <summary>Tons de cinza, de 0 a 255, que um ponto precisa mudar para contar.</summary>
    private const int Shade = 12;

    /// <summary>Menos que isto é ruído, mesmo com a tela parada. No Dark Souls III, um botão muda de 39 a 67 pontos.</summary>
    public const int Moved = 8;

    /// <summary>Tela que muda tanto sozinha esconderia um vazamento.</summary>
    private const int TooRestless = 100;

    /// <returns>Quantos pontos mudaram.</returns>
    public static int Difference(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after)
    {
        if (before.Length != after.Length) return Math.Max(before.Length, after.Length);
        var count = 0;
        for (var i = 0; i < before.Length; i++)
            if (Math.Abs(before[i] - after[i]) > Shade) count++;
        return count;
    }

    public static SelfTestEnd Judge(IReadOnlyList<TestPress> presses, int players)
    {
        var limits = Enumerable.Range(0, players).Select(p => presses.Select(x => x.Idle[p]).DefaultIfEmpty(int.MaxValue).Max()).ToList();
        if (limits.Any(l => l > TooRestless)) return SelfTestEnd.Unclear;
        bool HasMoved(TestPress press, int screen) => press.Changed[screen] >= Math.Max(Moved, 4 * limits[screen]);

        var others = presses.SelectMany(p => Enumerable.Range(0, players).Where(s => s != p.Player).Select(s => (p.Player, Screen: s, Moved: HasMoved(p, s)))).ToList();
        // Vazamento repete. Uma vez ou outra pode ser o próprio jogo mudando a tela: não acusa, mas também não aprova.
        if (others.GroupBy(o => (o.Player, o.Screen)).Any(g => g.Count(o => o.Moved) * 2 > g.Count())) return SelfTestEnd.Leaked;
        var leaks = others.Count(o => o.Moved);
        var answered = Enumerable.Range(0, players).All(p => presses.Any(x => x.Player == p) && presses.Count(x => x.Player == p && !HasMoved(x, p)) <= 1);
        return leaks == 0 && answered ? SelfTestEnd.Passed : SelfTestEnd.Unclear;
    }
}
