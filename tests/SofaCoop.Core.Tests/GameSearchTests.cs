using SofaCoop.Core.Games;

namespace SofaCoop.Core.Tests;

public class GameSearchTests
{
    private static readonly GameSearch<GameEntry> Search = Build(
        ("Portal 2", 900), ("Portal Knights", 50), ("It Takes Two", 800), ("Pokémon Café", 5), ("Overcooked! 2", 300), ("R.E.P.O.", 700),
        ("Baldur's Gate 3", 990), ("Lovers in a Dangerous Spacetime", 100), ("Super Bunny Man", 90), ("Reportal", 999), ("Castle Crashers®", 400));

    [Theory]
    [InlineData("portal", "Portal 2,Portal Knights,Reportal")]
    [InlineData("PORTAL 2", "Portal 2")]
    [InlineData("knights portal", "Portal Knights")]
    [InlineData("pokemon cafe", "Pokémon Café")]
    [InlineData("overcooked 2", "Overcooked! 2")]
    [InlineData("repo", "R.E.P.O.,Reportal")]
    [InlineData("baldurs", "Baldur's Gate 3")]
    [InlineData("itt", "It Takes Two")]
    [InlineData("castle crashers", "Castle Crashers®")]
    [InlineData("bunnyman", "Super Bunny Man")]
    [InlineData("portla", "Portal 2,Portal Knights")]
    [InlineData("overcoked", "Overcooked! 2")]
    [InlineData("spaceetime", "Lovers in a Dangerous Spacetime")]
    [InlineData("crushers", "Castle Crashers®")]
    [InlineData("xyzw", "")]
    public void Acha_como_a_pessoa_digita(string query, string expected)
    {
        var (best, total) = Search.Find(query, 10);
        Assert.Equal(expected, string.Join(",", best.Select(g => g.Name)));
        Assert.Equal(best.Count, total);
    }

    [Fact]
    public void Sem_busca_mostra_os_mais_conhecidos_e_respeita_filtro_e_limite()
    {
        var (best, total) = Search.Find("  ", 2);
        Assert.Equal(["Reportal", "Baldur's Gate 3"], best.Select(g => g.Name));
        Assert.Equal(11, total);
        Assert.Equal("Portal Knights", Assert.Single(Search.Find("portal", 10, g => g.Reviews < 60).Best).Name);
    }

    [Fact]
    public void Lista_e_lida_com_todas_as_marcas()
    {
        var games = GameList.Read(new StringReader("# steam 2026-01-01\n620\tscvofpqdmu\t10\t97\tPortal 2\t\t-\n\n7\t\t0\t0\tNada\t0123456789abcdef0123456789abcdef01234567/library_capsule.jpg\t\n"));
        Assert.Equal(2, games.Count);
        Assert.Equal((620u, "Portal 2", 10, 97), (games[0].AppId, games[0].Name, games[0].Reviews, games[0].Positive));
        Assert.All(Enum.GetValues<GameTraits>().Where(t => t != GameTraits.None), t => Assert.True(games[0].Has(t)));
        Assert.Equal(GameTraits.None, games[1].Traits);
    }

    [Theory]
    [InlineData("1\ts\t0\t0")]
    [InlineData("1\tz\t0\t0\tNome\t\t")]
    [InlineData("-1\ts\t0\t0\tNome\t\t")]
    [InlineData("1\ts\t0\t0\tNome\t../../x.jpg\t")]
    [InlineData("1\ts\t0\t0\tNome\t//outro.site/x.jpg\t")]
    [InlineData("1\ts\t0\t0\tNome\t\tx.jpg?y=1")]
    [InlineData("1\ts\t0\t0\tNome\tx.exe\t")]
    public void Lista_estragada_e_recusada(string line) => Assert.Throws<FormatException>(() => GameList.Read(new StringReader(line)));

    private static GameSearch<GameEntry> Build(params (string Name, int Reviews)[] games) =>
        new(games.Select((g, i) => new GameEntry((uint)i + 1, g.Name, GameTraits.Local, g.Reviews, 90)), g => g.Name, g => g.Reviews);
}
