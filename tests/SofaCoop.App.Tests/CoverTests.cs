using Avalonia.Headless.XUnit;
using SofaCoop.App.Localization;
using SofaCoop.App.Screens;
using SofaCoop.App.Services;
using SofaCoop.Core;
using SofaCoop.Platform.Steam;

namespace SofaCoop.App.Tests;

public class CoverTests
{
    private static readonly byte[] Pixel = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [AvaloniaFact]
    public void Capa_vem_da_Steam_uma_vez_e_fica_guardada()
    {
        using var couch = new Couch { Image = Pixel };
        couch.Choose(Texts.TabPopular);
        var portal = couch.Expect<LibraryScreen>().Games.Single(g => g.Name == "Portal 2");
        couch.WaitUntil(() => portal.Art.Cover is not null);
        Assert.Contains("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/library_600x900.jpg", couch.ImagesAsked);
        Assert.True(File.Exists(Path.Combine(couch.Service.DataFolder, "covers", "620-library_600x900.jpg")));

        // Outra abertura do programa, sem internet.
        var again = new CoverStore(null, Path.Combine(couch.Service.DataFolder, "covers"), new Sources.CoverDownloader(new NoInternet()), couch.Service.Log);
        var task = again.LoadAsync(620, couch.Service.Games.Entry(620), ArtKind.Cover, TestContext.Current.CancellationToken);
        couch.WaitUntil(() => task.IsCompleted);
        Assert.NotNull(again.Peek(620, ArtKind.Cover));
    }

    [AvaloniaFact]
    public void O_que_nao_e_imagem_nao_e_guardado_e_o_poster_desenhado_fica()
    {
        using var couch = new Couch { Image = "<html>entre na rede do hotel</html>"u8.ToArray() };
        couch.Choose(Texts.TabPopular);
        couch.WaitUntil(() => couch.ImagesAsked.Count > 3);
        for (var i = 0; i < 20; i++) couch.WaitUntil(() => true);
        Assert.All(couch.Expect<LibraryScreen>().Games, g => Assert.Null(g.Art.Cover));
        var folder = Path.Combine(couch.Service.DataFolder, "covers");
        Assert.True(!Directory.Exists(folder) || Directory.GetFiles(folder).Length == 0);
        couch.CheckReadable();
    }

    [AvaloniaFact]
    public void Listas_trocam_com_LB_e_RB_e_o_foco_volta_ao_jogo_aberto()
    {
        using var couch = new Couch();
        var home = couch.Expect<LibraryScreen>();
        Assert.Equal([Texts.TabCoop, Texts.TabOwned, Texts.TabPopular, Texts.TabPrograms], home.Tabs.Select(t => t.Text));
        couch.Press(PadButtons.LeftShoulder);
        Assert.Equal(["Lutas Grátis"], home.Games.Select(g => g.Name));
        couch.Press(PadButtons.LeftShoulder);
        Assert.Equal(Texts.TabPopular, home.Tabs.Single(t => t.Selected).Text);
        for (var i = 0; i < 6; i++) couch.Press(PadButtons.Right);
        var chosen = home.Chosen!;
        Assert.Same(chosen, couch.Focused.DataContext);
        Assert.Same(chosen.Art, home.Backdrop);
        couch.CheckReadable();
        couch.Capture("21-lista-andando");
        couch.Press(PadButtons.A);
        Assert.Equal(chosen.Name, couch.Expect<GameInfoScreen>().Title);
        couch.Press(PadButtons.B);
        Assert.Equal(chosen.Name, couch.Expect<LibraryScreen>().Chosen!.Name);
        Assert.Equal(chosen.Name, Assert.IsType<GameCard>(couch.Focused.DataContext).Name);
    }

    [AvaloniaFact]
    public void Erro_no_meio_do_caminho_nao_deixa_o_inicio_sem_capas()
    {
        using var couch = new Couch { Image = Pixel };
        couch.Shell.ShowError(new InvalidOperationException("teste"), couch.Shell.Current, () => { });
        couch.Press(PadButtons.B);
        var home = couch.Expect<LibraryScreen>();
        couch.Press(PadButtons.RightShoulder);
        couch.Press(PadButtons.RightShoulder);
        couch.WaitUntil(() => home.Games.All(g => g.Art.Cover is not null));
    }

    /// <summary>Com a Steam e a internet de verdade, para olhar as telas. Só lê.</summary>
    [AvaloniaFact]
    public void Telas_com_o_catalogo_de_verdade()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("SOFACOOP_TESTES_DE_REDE") == "1", "precisa de internet");
        using var couch = new Couch();
        using var box = new Integration.Tests.Sandbox();
        var shell = new Shell(new CoopService(new CoopServiceOptions(Path.Combine(box.StatePath, "real")) { Steam = SteamLibrary.Detect(), Start = _ => { } }));
        couch.UseReal(shell);
        void Show(string name)
        {
            // A internet responde quando quer: três segundos bastam para olhar.
            for (var end = System.Diagnostics.Stopwatch.StartNew(); end.ElapsedMilliseconds < 3000; Thread.Sleep(20)) couch.WaitUntil(() => true);
            couch.CheckReadable();
            couch.Capture(name);
        }

        Show("40-real-inicio");
        for (var tab = 1; tab < 4; tab++)
        {
            couch.Press(PadButtons.RightShoulder);
            couch.Press(PadButtons.Right);
            couch.Press(PadButtons.Right);
            Show($"4{tab}-real-lista");
        }

        shell.OpenSearch();
        Show("44-real-busca");
        foreach (var letter in "darksouls") ((SearchScreen)shell.Current).Type(letter.ToString());
        Assert.Contains(((SearchScreen)shell.Current).Results, r => r.Name == "DARK SOULS™ III");
        Show("45-real-dark-souls");
        ((SearchScreen)shell.Current).Results[0].Open.Execute(null);
        Show("46-real-jogo");
        shell.Go(new GameScreen(shell, shell.Service.Recipes.Single(r => r.Id == "peak-local-split-screen")));
        Show("47-real-peak");
    }

    private sealed class NoInternet : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("sem internet");
    }
}
