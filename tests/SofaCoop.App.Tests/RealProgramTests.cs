using System.Diagnostics;
using SofaCoop.App.Services;
using SofaCoop.Core.Recipes;
using SofaCoop.Integration.Tests;
using SofaCoop.Platform.Install;

namespace SofaCoop.App.Tests;

/// <summary>
/// Instala pelo launcher, abre de verdade e remove cada programa avulso. Abre janelas na tela de quem roda.
/// Prova que o programa abre neste computador. Não prova que dá para jogar em dois.
/// </summary>
public class RealProgramTests
{
    public static bool Enabled => Environment.GetEnvironmentVariable("SOFACOOP_TESTES_DE_ABRIR") == "1";

    public static TheoryData<string> Programs => new(Catalog.Load().Where(r => r.Mode == CoopMode.Standalone).Select(r => r.Id));

    [Theory(Skip = "Defina SOFACOOP_TESTES_DE_ABRIR=1 para abrir os programas de verdade", SkipUnless = nameof(Enabled))]
    [MemberData(nameof(Programs))]
    public async Task Programa_instala_abre_e_sai(string id)
    {
        using var box = new Sandbox();
        var data = Path.Combine(box.StatePath, "dados");
        if (Environment.GetEnvironmentVariable("SOFACOOP_PACOTES") is { Length: > 0 } cache)
        {
            // Só economiza internet: o launcher confere o hash do mesmo jeito.
            Directory.CreateDirectory(Path.Combine(data, "downloads"));
            foreach (var hash in Catalog.Load().Single(r => r.Id == id).Packages.Select(p => p.Sha256 + ".zip").Where(f => File.Exists(Path.Combine(cache, f))))
                File.Copy(Path.Combine(cache, hash), Path.Combine(data, "downloads", hash));
        }

        Process? process = null;
        var service = new CoopService(new CoopServiceOptions(data) { Start = info => process = Process.Start(info) });
        var recipe = service.Recipes.Single(r => r.Id == id);
        await service.InstallAsync(service.GetStatus(recipe), new Progress<InstallProgress>(), TestContext.Current.CancellationToken);
        _ = await service.PlayAsync(service.GetStatus(recipe));
        try
        {
            var limit = Stopwatch.StartNew();
            while (process!.MainWindowHandle == 0 && limit.Elapsed < TimeSpan.FromSeconds(40))
            {
                Assert.False(process.HasExited, "fechou sozinho");
                await Task.Delay(200, TestContext.Current.CancellationToken);
                process.Refresh();
            }

            Assert.NotEqual(0, process.MainWindowHandle);
            await Task.Delay(TimeSpan.FromSeconds(6), TestContext.Current.CancellationToken);
            process.Refresh();
            Assert.False(process.HasExited, "abriu e fechou");
            TestContext.Current.TestOutputHelper!.WriteLine($"{id}: janela \"{process.MainWindowTitle}\", responde: {process.Responding}");
        }
        finally
        {
            if (!process!.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            process.Dispose();
        }

        await service.RestoreAsync(service.GetStatus(recipe), RestoreMode.SetAsideChanged);
        var status = service.GetStatus(recipe);
        Assert.Null(status.Installed);
        Assert.False(File.Exists(Path.Combine(status.Game!.Folder, recipe.Game.Executable.Value)));
    }
}
