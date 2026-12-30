using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Planning;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.JoyCons;
using SofaCoop.Platform.Steam;
using SofaCoop.Sources;

namespace SofaCoop.App.Tests;

public class TextTests
{
    [Fact]
    public void Todo_erro_diz_o_que_houve_e_o_que_fazer()
    {
        var kinds = Enum.GetNames<InstallFailure>().Concat(Enum.GetNames<DownloadFailure>()).Concat(Enum.GetNames<PlanProblemKind>())
            .Concat(Enum.GetNames<LaunchFailure>()).Concat(Enum.GetNames<DriverFailure>()).Append("GameNotReady").Append("ManualDownload").Append("Unexpected").ToList();
        Assert.All(kinds, kind =>
        {
            var (what, next) = Texts.Error(kind);
            Assert.NotEmpty(what);
            Assert.NotEmpty(next);
        });
        var known = Entries().Where(k => k.StartsWith("Error_", StringComparison.Ordinal)).Select(k => k.Split('_')[1]).Distinct();
        Assert.Equal(kinds.Order(), known.Order());
    }

    [Fact]
    public void Todo_texto_usado_existe_e_nenhum_sobra()
    {
        var used = typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Static).ToList();
        Assert.All(used, p => Assert.NotEmpty((string)p.GetValue(null)!));
        Assert.Equal(used.Select(p => p.Name).Order(), Entries().Where(k => !k.StartsWith("Error_", StringComparison.Ordinal)).Order());
    }

    [Fact]
    public void Catalogo_embutido_carrega() => Assert.Contains(Catalog.Load(), r => r.Id == "peak-local-split-screen");

    [Fact]
    public void Busca_no_catalogo_inteiro_e_rapida()
    {
        var catalog = new GameCatalog(Catalog.Load(), Catalog.LoadGames(), new HashSet<uint> { 413150 });
        string[] queries = ["", "p", "portal", "it takes two", "cuphaed", "zzzzzz", "lovers in a dangerous", "r.e.p.o", "mario"];
        foreach (var query in queries) catalog.Find(query, CatalogFilter.All, 40);
        var worst = queries.Max(query =>
        {
            // O melhor de cinco: mede a busca, não o que mais o computador estava fazendo.
            return Enumerable.Range(0, 5).Min(_ =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                catalog.Find(query, CatalogFilter.All, 40);
                return clock.Elapsed.TotalMilliseconds;
            });
        });
        TestContext.Current.TestOutputHelper!.WriteLine($"pior busca: {worst:0.0} ms");
        Assert.True(worst < 100, $"{worst} ms");
        Assert.Equal("Portal 2", catalog.Find("portal 2", CatalogFilter.All, 5).Best[0].Name);
        Assert.Contains(catalog.Find("cuphaed", CatalogFilter.All, 5).Best, i => i.Name == "Cuphead");
        Assert.Equal("repo-split-screen", catalog.Find("repo", CatalogFilter.All, 5).Best[0].Recipe?.Id);
        Assert.Equal("Stardew Valley", catalog.Find("", CatalogFilter.Owned, 5).Best.Single().Name);
    }

    private static IEnumerable<string> Entries() =>
        new ResourceManager(typeof(Texts)).GetResourceSet(CultureInfo.InvariantCulture, true, true)!.Cast<DictionaryEntry>().Select(e => (string)e.Key);
}
