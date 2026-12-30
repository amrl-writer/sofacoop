using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.Steam;
using SofaCoop.Sources;

namespace SofaCoop.Integration.Tests;

/// <summary>
/// Baixa os pacotes reais da origem e instala numa pasta que imita o jogo.
/// Prova que a receita combina com os pacotes. Não prova que o mod funciona no jogo.
/// </summary>
public class RealPackageTests
{
    public static bool Enabled => Environment.GetEnvironmentVariable("SOFACOOP_TESTES_DE_REDE") == "1";

    public static TheoryData<string> Recipes => new(Directory.GetFiles(FindCatalog(), "*.json").Select(p => Path.GetFileNameWithoutExtension(p)));

    [Theory(Skip = "Defina SOFACOOP_TESTES_DE_REDE=1 para baixar os pacotes reais", SkipUnless = nameof(Enabled))]
    [MemberData(nameof(Recipes))]
    public async Task Receita_instala_e_desfaz_com_os_pacotes_reais(string id)
    {
        using var box = new Sandbox();
        var recipe = RecipeReader.Read(await File.ReadAllBytesAsync(Path.Combine(FindCatalog(), id + ".json"), TestContext.Current.CancellationToken));
        var standalone = recipe.Mode == CoopMode.Standalone;
        if (!standalone) box.Put(recipe.Game.Executable.Value, "falso");
        foreach (var required in recipe.Prepare.OfType<RequireFileOperation>()) box.Put(required.Path.Value, "{}");
        var before = box.Snapshot();

        using var downloader = new PackageDownloader();
        var packages = new Dictionary<string, IPackageContents>();
        foreach (var package in recipe.Packages)
        {
            Assert.True(PackageReference.TryParse(package.Source, package.Ref, out var reference));
            var file = Path.Combine(box.UserPath, package.Id + ".zip");
            if (reference.DownloadUri is null)
            {
                // Só a pessoa pode baixar do Nexus.
                var found = new DirectoryInfo(UserFolders.Downloads()!).EnumerateFiles().FirstOrDefault(f => f.Length == package.SizeBytes && FileHash.Compute(f.FullName) == package.Sha256);
                Assert.SkipWhen(found is null, $"{package.Id} só dá para baixar à mão, e não está em Downloads");
                found!.CopyTo(file);
            }
            else await downloader.DownloadAsync(reference.DownloadUri!, file, package.Sha256, package.SizeBytes, null, TestContext.Current.CancellationToken);
            Assert.Equal(package.SizeBytes, new FileInfo(file).Length);
            packages[package.Id] = box.OpenAny(file);
        }

        if (recipe.Launch.Copies is { } setup)
        {
            var copies = new GameCopies(recipe, new InstalledGame(recipe.Game.SteamAppId, box.GamePath, null, true), box.UserPath, box.Environment);
            copies.Build(packages);
            Assert.True(copies.IsCurrent);
            // O que a receita configura tem de existir no pacote, ou o mod não lê.
            foreach (var player in Enumerable.Range(1, recipe.Players.Max))
            {
                Assert.True(File.Exists(copies.Prepare(new(player, recipe.Players.Max, "kbm", default, "sala", null)).FileName));
                Assert.All(setup.Ini, i => Assert.True(File.Exists(Path.Combine(copies.FolderOf(player), i.File.Value))));
            }

            copies.Remove();
            Assert.Equal(before, box.Snapshot());
            return;
        }

        var plan = InstallPlanner.Create(recipe, packages, new GameFolder(box.GamePath));
        box.Installer().Install(plan, packages, null);
        if (standalone) Assert.Equal(box.At(recipe.Game.Executable.Value), GameLauncher.Prepare(recipe, new GameFolder(box.GamePath), box.Installer().Installed!, null).FileName);
        else
        {
            // Sem o carregador e um mod na pasta certa, o jogo abre sem mod.
            var melon = Directory.Exists(box.At("MelonLoader"));
            Assert.True(File.Exists(box.At(melon ? "version.dll" : "winhttp.dll")));
            Assert.True(File.Exists(box.At(melon ? "MelonLoader/net6/MelonLoader.dll" : "BepInEx/core/BepInEx.Preloader.dll")));
            Assert.NotEmpty(Directory.GetFiles(box.At(melon ? "Mods" : "BepInEx/plugins"), "*.dll", SearchOption.AllDirectories));
            // Sem isto, o registro não mostra quando o mod falha.
            if (!melon) Assert.Contains("WriteUnityLog = true", await File.ReadAllTextAsync(box.At("BepInEx/config/BepInEx.cfg"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }

        Assert.Empty(box.Installer().FindChanges());
        box.Installer().Uninstall(RestoreMode.KeepChanged);
        Assert.Equal(before, box.Snapshot());
    }

    private static string FindCatalog()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Path.Combine(dir.FullName, "catalog", "recipes") is var path && Directory.Exists(path)) return path;
        throw new DirectoryNotFoundException("catalog/recipes");
    }
}
