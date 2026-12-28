using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using SofaCoop.App.Localization;
using SofaCoop.App.Services;
using SofaCoop.Core.Planning;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.Steam;
using SofaCoop.Sources;

namespace SofaCoop.App.Tests;

public class TextTests
{
    [Fact]
    public void Todo_erro_diz_o_que_houve_e_o_que_fazer()
    {
        var kinds = Enum.GetNames<InstallFailure>().Concat(Enum.GetNames<DownloadFailure>()).Concat(Enum.GetNames<PlanProblemKind>())
            .Concat(Enum.GetNames<LaunchFailure>()).Append("GameNotReady").Append("Unexpected").ToList();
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

    private static IEnumerable<string> Entries() =>
        new ResourceManager(typeof(Texts)).GetResourceSet(CultureInfo.InvariantCulture, true, true)!.Cast<DictionaryEntry>().Select(e => (string)e.Key);
}
