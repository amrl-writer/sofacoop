using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;
using SofaCoop.Sources;

namespace SofaCoop.Integration.Tests;

/// <summary>
/// Baixa os pacotes reais da origem e instala numa pasta que imita o jogo.
/// Prova que a receita combina com os pacotes. Não prova que o mod funciona no jogo.
/// </summary>
public class RealPackageTests
{
    public static bool Enabled => Environment.GetEnvironmentVariable("SOFACOOP_TESTES_DE_REDE") == "1";

    [Fact(Skip = "Defina SOFACOOP_TESTES_DE_REDE=1 para baixar os pacotes reais", SkipUnless = nameof(Enabled))]
    public async Task Peak_instala_e_desfaz_com_os_pacotes_reais()
    {
        using var box = new Sandbox();
        box.Put("PEAK.exe", "falso");
        box.Put("PEAK_Data/ScriptingAssemblies.json", "{}");
        var before = box.Snapshot();
        var recipe = RecipeReader.Read(await File.ReadAllBytesAsync(FindRecipe("peak-local-split-screen"), TestContext.Current.CancellationToken));

        using var downloader = new PackageDownloader();
        var packages = new Dictionary<string, IPackageContents>();
        foreach (var package in recipe.Packages)
        {
            Assert.True(PackageReference.TryParse(package.Source, package.Ref, out var reference));
            var file = Path.Combine(box.UserPath, package.Id + ".zip");
            await downloader.DownloadAsync(reference.DownloadUri!, file, package.Sha256, package.SizeBytes, null, TestContext.Current.CancellationToken);
            Assert.Equal(package.SizeBytes, new FileInfo(file).Length);
            packages[package.Id] = box.OpenZip(file);
        }

        var plan = InstallPlanner.Create(recipe, packages, new GameFolder(box.GamePath));
        box.Installer().Install(plan, packages, null);
        Assert.True(File.Exists(box.At("BepInEx/core/BepInEx.Preloader.dll")));
        Assert.True(File.Exists(box.At("doorstop_config.ini")));
        Assert.Equal(318464, new FileInfo(box.At("BepInEx/plugins/LeFinnaBust-PEAK_Local_Split_Screen/PeakSplitScreen.dll")).Length);
        Assert.False(File.Exists(box.At("manifest.json")));

        box.Installer().Uninstall(RestoreMode.KeepChanged);
        Assert.Equal(before, box.Snapshot());
    }

    private static string FindRecipe(string id)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Path.Combine(dir.FullName, "catalog", "recipes", id + ".json") is var path && File.Exists(path)) return path;
        throw new FileNotFoundException(id);
    }
}
