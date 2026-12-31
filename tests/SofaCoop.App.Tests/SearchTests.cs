using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SofaCoop.App.Localization;
using SofaCoop.App.Screens;
using SofaCoop.Core;

namespace SofaCoop.App.Tests;

public class SearchTests
{
    [AvaloniaFact]
    public void Procura_escolhe_e_volta_so_com_controle()
    {
        using var couch = new Couch();
        couch.Choose(Texts.SearchTitle);
        var search = couch.Expect<SearchScreen>();
        Assert.Equal(["Jogo de Teste", "Lutas Grátis", "Stardew Valley"], search.Results.Take(3).Select(r => r.Name));
        couch.CheckReadable();
        couch.Capture("15-busca");
        foreach (var letter in "PORTAL") couch.Choose(letter.ToString());
        Assert.Equal("Portal 2", Assert.Single(search.Results).Name);
        couch.CheckReadable();
        couch.Capture("16-busca-portal");

        // Também de uma tecla bem mais baixa que o único resultado.
        couch.MoveTo("9");
        couch.Press(PadButtons.Right);
        Assert.IsType<SearchResult>(couch.Focused.DataContext);
        couch.MoveTo("L");
        // Da última coluna do teclado, direita leva ao resultado ao lado.
        var path = couch.Focused.DataContext + "";
        couch.Press(PadButtons.Right);
        path += " > " + couch.Focused.DataContext;
        Assert.True(couch.Focused.DataContext is SearchResult, path);
        couch.Press(PadButtons.A);
        var info = couch.Expect<GameInfoScreen>();
        Assert.Equal(Texts.InfoSameScreen, info.Good);
        couch.CheckReadable();
        couch.Capture("17-jogo-do-catalogo");
        Uri? page = null;
        couch.Shell.OpenPage = uri =>
        {
            page = uri;
            return Task.CompletedTask;
        };
        couch.Choose(Texts.SeeInStore);
        Assert.Equal("steam://store/620", page?.AbsoluteUri);

        // Voltar leva à mesma busca, com o foco no jogo que estava aberto; mais uma vez, à biblioteca.
        couch.Press(PadButtons.B);
        Assert.Same(search, couch.Expect<SearchScreen>());
        Assert.Equal("Portal 2", Assert.IsType<SearchResult>(couch.Focused.DataContext).Name);
        couch.Press(PadButtons.B);
        couch.Expect<LibraryScreen>();
    }

    [AvaloniaFact]
    public void Teclado_do_computador_escreve_apaga_e_abre()
    {
        using var couch = new Couch();
        couch.Choose(Texts.SearchTitle);
        var search = couch.Expect<SearchScreen>();
        void Key(PhysicalKey key)
        {
            couch.Window.KeyPressQwerty(key, RawInputModifiers.None);
            couch.Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        }

        couch.Window.KeyTextInput("stardew");
        Key(PhysicalKey.Space);
        couch.Window.KeyTextInput("valei");
        Assert.Equal("stardew valei", search.Query);
        Assert.Equal(Texts.SearchNothing, search.Count);
        // Sem resultado, Enter não aciona a tecla que está com o foco.
        Key(PhysicalKey.Enter);
        Assert.Equal("stardew valei", search.Query);
        Key(PhysicalKey.Backspace);
        Key(PhysicalKey.Backspace);
        Assert.Equal("Stardew Valley", Assert.Single(search.Results).Name);
        Key(PhysicalKey.Enter);
        Assert.Equal("Stardew Valley", couch.Expect<GameInfoScreen>().Title);
        // Jogo que a Steam daqui conhece e não está instalado.
        Assert.Equal([Texts.InstallFromSteam, Texts.SeeInStore, Texts.GoBack], ((GameInfoScreen)couch.Shell.Current).Actions.Select(a => a.Text));
        Key(PhysicalKey.Escape);
        couch.Expect<SearchScreen>();
        // Segurar apaga tudo e para: não sai da busca sem querer.
        for (var i = 0; i < 30; i++) couch.Window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        couch.Window.KeyReleaseQwerty(PhysicalKey.Backspace, RawInputModifiers.None);
        Assert.Equal("", search.Query);
        couch.Expect<SearchScreen>();
        // Sem nada para apagar, a mesma tecla volta.
        Key(PhysicalKey.Backspace);
        couch.Expect<LibraryScreen>();
    }

    [AvaloniaFact]
    public void Filtros_separam_os_jogos()
    {
        using var couch = new Couch();
        couch.Choose(Texts.SearchTitle);
        var search = couch.Expect<SearchScreen>();
        string[] Filter(string text)
        {
            couch.Choose(text);
            Assert.Equal(text, Assert.Single(search.Filters, f => f.Selected).Text);
            return [.. search.Results.Select(r => r.Name)];
        }

        couch.Press(PadButtons.RightShoulder);
        Assert.Equal(Texts.FilterReady, Assert.Single(search.Filters, f => f.Selected).Text);
        Assert.Equal("Jogo de Teste", Assert.IsType<SearchResult>(couch.Focused.DataContext).Name);
        Assert.Equal(["Jogo de Teste", "Lutas Grátis"], Filter(Texts.FilterReady));
        Assert.Equal(["Jogo de Teste", "Stardew Valley"], Filter(Texts.FilterOwned));
        Assert.DoesNotContain("Valheim", Filter(Texts.FilterSameScreen));
        Assert.Equal(["Lutas Grátis", "Brawlhalla"], Filter(Texts.FilterFree));
        Assert.Empty(Filter(Texts.FilterRecomps));
        Assert.Empty(Filter(Texts.FilterEmulators));
        couch.CheckReadable();
    }

    [AvaloniaFact]
    public void Programa_avulso_instala_abre_e_sai()
    {
        using var couch = new Couch();
        couch.Choose(Texts.SearchTitle);
        couch.Choose(Texts.FilterFree);
        couch.Expect<SearchScreen>().Results[0].Open.Execute(null);
        couch.Expect<GameScreen>();
        couch.Choose(Texts.InstallProgram);
        couch.Expect<PlanScreen>();
        couch.CheckReadable();
        couch.Choose(Texts.PlanStart);
        Assert.Equal(Texts.InstalledNow, couch.Expect<GameScreen>().Notice);
        couch.CheckReadable();
        couch.Capture("18-programa-instalado");
        var folder = Path.Combine(couch.Service.DataFolder, "apps", "lutas");
        couch.Choose(Texts.OpenProgram);
        couch.Choose(Texts.OpenGame);
        couch.Expect<GameScreen>();
        Assert.Equal(Path.Combine(folder, "Lutas.exe"), Assert.Single(couch.Started).FileName);
        couch.GameEnd.SetResult(SofaCoop.Platform.Steam.PlayEnd.NeverOpened);
        couch.WaitUntil(() => (couch.Shell.Current as GameScreen)?.Warning == Texts.PlayProgramNeverOpened);

        // O save criado pelo programa não some.
        File.WriteAllText(Path.Combine(folder, "save.dat"), "progresso");
        couch.Choose(Texts.RemoveProgram);
        couch.WaitUntil(() => couch.Shell.Current is GameScreen { Notice: not null } g && g.Notice == Texts.ProgramRemoved);
        couch.Expect<GameScreen>();
        Assert.Equal(["save.dat"], Directory.GetFiles(folder).Select(Path.GetFileName));

        // Pasta apagada à mão depois de instalar: dá para instalar de novo.
        couch.Choose(Texts.InstallProgram);
        couch.Choose(Texts.PlanStart);
        couch.WaitUntil(() => couch.Shell.Current is GameScreen { Notice: not null } g && g.Notice == Texts.InstalledNow);
        Directory.Delete(folder, recursive: true);
        couch.Press(PadButtons.B);
        couch.Expect<SearchScreen>().Results[0].Open.Execute(null);
        couch.Expect<GameScreen>();
        couch.Choose(Texts.InstallProgram);
        couch.Choose(Texts.PlanStart);
        couch.WaitUntil(() => couch.Shell.Current is GameScreen { Notice: not null } g && g.Notice == Texts.InstalledNow);
        Assert.True(File.Exists(Path.Combine(folder, "Lutas.exe")));
    }

    /// <summary>O caminho do Dark Souls III: baixar no Nexus é o único clique fora do launcher.</summary>
    [AvaloniaFact]
    public void Jogo_com_uma_pasta_por_pessoa_espera_o_download_e_faz_o_resto_sozinho()
    {
        using var couch = new Couch(mode: "dual-instance", maxPlayers: 2, source: "\"nexus\", \"ref\": \"jogo/12\"",
            launch: """{ "kind": "multiInstance", "inputIsolatedOn": "2026-12-30", "copies": { "aspect": "16:9", "ini": [{ "file": "mod.ini", "section": "a", "key": "nome", "value": "Jogador {player}" }] } }""",
            extraRecipeField: """ "prepare": [{ "op": "backupPath", "root": "roamingAppData", "path": "Jogo" }], """);
        var before = FlowTests.Snapshot(couch.GamePath);
        var opened = new List<Uri>();
        couch.Shell.OpenPage = uri =>
        {
            opened.Add(uri);
            return Task.CompletedTask;
        };
        couch.Press(PadButtons.A);
        couch.Choose(Texts.InstallCoop);
        Assert.Contains(Texts.PlanCopies, couch.Expect<PlanScreen>().Steps);
        couch.CheckReadable();
        couch.Capture("21-plano-uma-pasta-por-pessoa");
        couch.Choose(Texts.PlanStart);
        couch.Expect<ManualDownloadScreen>();
        couch.CheckReadable();
        couch.Capture("22-baixar-no-nexus");
        couch.Choose(Texts.ManualOpen);
        Assert.Equal("https://www.nexusmods.com/jogo/mods/12?tab=files", Assert.Single(opened).AbsoluteUri);

        // Um arquivo do mesmo tamanho não engana, e o nome não importa.
        Directory.CreateDirectory(couch.Downloads);
        File.WriteAllBytes(Path.Combine(couch.Downloads, "errado.zip"), new byte[couch.ModPackage.Length]);
        Assert.NotNull(couch.Service.FindManual(couch.Service.Recipes[0]));
        // Versão que não é a conferida: a tela diz, em vez de esperar para sempre.
        File.WriteAllText(Path.Combine(couch.Downloads, "Mod-12-9-9-1.zip"), "versão nova");
        couch.WaitUntil(() => couch.Shell.Current is ManualDownloadScreen { Problem: not null });
        couch.CheckReadable();
        couch.Capture("23-nexus-versao-errada");
        var restored = false;
        couch.Shell.Restore = () => restored = true;
        // Falhou depois do download: tentar de novo repete a instalação.
        couch.Box.Environment.Free = 1;
        File.WriteAllBytes(Path.Combine(couch.Downloads, "Mod (1).zip"), couch.ModPackage);
        couch.WaitUntil(() => couch.Shell.Current is ErrorScreen e && e.What == Texts.Error("NotEnoughSpace").What);
        couch.Box.Environment.Free = long.MaxValue;
        couch.Choose(Texts.TryAgain);
        couch.WaitUntil(() => couch.Shell.Current is GameScreen g && g.Notice == Texts.InstalledNow);
        Assert.True(restored);
        Assert.Equal(before, FlowTests.Snapshot(couch.GamePath));

        // A Steam atualizou o jogo: as pastas são montadas de novo sem perguntar nada.
        File.WriteAllText(Path.Combine(couch.GamePath, "novo.pak"), "novo");
        couch.Box.Environment.OnlyRunning = "steam.exe";
        couch.Connect(2);
        // E o arquivo do mod sumiu do computador: pede de novo e segue até abrir.
        var kept = Path.Combine(couch.Downloads, "Mod (1).zip");
        var away = Path.Combine(couch.GamePath, "..", "guardado.zip");
        File.Move(kept, away);
        foreach (var file in Directory.GetFiles(Path.Combine(couch.Box.StatePath, "dados", "downloads"))) File.Delete(file);
        couch.Choose(Texts.PlayCoop);
        couch.Expect<PadsScreen>();
        couch.Choose(Texts.OpenGame);
        couch.Expect<ManualDownloadScreen>();
        File.Move(away, kept);
        couch.WaitUntil(() => couch.Shell.Current is GameScreen && couch.Started.Count == 2);
        var folders = couch.Started.Select(s => Path.GetDirectoryName(s.FileName)!).ToList();
        Assert.Equal(["1", "2"], folders.Select(Path.GetFileName));
        Assert.All(folders, f => Assert.True(File.Exists(Path.Combine(f, "novo.pak"))));
        Assert.Contains("nome = Jogador 2", File.ReadAllText(Path.Combine(folders[1], "mod.ini")), StringComparison.Ordinal);
        Assert.NotEqual(couch.Started[0].Environment["APPDATA"], couch.Started[1].Environment["APPDATA"]);
        var save = Path.Combine(couch.Started[1].Environment["APPDATA"]!, "Jogo", "save");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        File.WriteAllText(save, "progresso");
        couch.CopiesClosed.SetResult();
        Couch.Settle();

        couch.Choose(Texts.Restore);
        couch.WaitUntil(() => couch.Shell.Current is GameScreen g && !g.Actions.Any(a => a.Text == Texts.PlayCoop));
        Assert.All(folders, f => Assert.False(Directory.Exists(f)));
        Assert.Equal("progresso", File.ReadAllText(save));
    }

    [AvaloniaFact]
    public void Jogo_de_varias_copias_pede_o_codigo_uma_vez_e_abre_tudo()
    {
        using var couch = new Couch(mode: "dual-instance", launch: """{ "kind": "multiInstance", "inputIsolatedOn": "2026-12-30", "arguments": ["--split-p={player}", "--split-d={device}", "--split-id={photonAppId}", "--split-h={height}"] }""");
        couch.Press(PadButtons.A);
        couch.Choose(Texts.InstallCoop);
        couch.Choose(Texts.PlanStart);
        couch.Expect<GameScreen>();
        couch.Choose(Texts.PlayCoop);
        var photon = couch.Expect<PhotonScreen>();
        couch.CheckReadable();
        couch.Capture("19-photon");
        couch.Clipboard = "outra coisa";
        couch.Choose(Texts.PhotonPaste);
        Assert.Equal(Texts.PhotonInvalid, photon.Problem);
        couch.CheckReadable();
        couch.Clipboard = "1b4e28ba-2fa1-11d2-883f-0016d3cca427";
        couch.Choose(Texts.PhotonPaste);

        // Um controle só: o teclado completa, e a tela não diz que falta controle.
        Assert.Equal("Jogador 1: Controle 1   Jogador 2: teclado e mouse", couch.Expect<PadsScreen>().Assignment);
        Assert.Null(couch.Expect<PadsScreen>().Missing);
        couch.Connect(3);
        couch.Press(PadButtons.X);
        // Controle ligado à toa não vira mais uma tela: quem escolhe é a pessoa.
        Assert.Equal("Jogador 1: Controle 1   Jogador 2: Controle 2", couch.Expect<PadsScreen>().Assignment);
        couch.Choose(Texts.Format(Texts.PlayersCount, 2));
        Assert.Equal("Jogador 1: Controle 1   Jogador 2: Controle 2   Jogador 3: Controle 3", couch.Expect<PadsScreen>().Assignment);
        couch.Choose(Texts.Format(Texts.LayoutChoice, Texts.LayoutOneBelow));
        Assert.Equal(Texts.Format(Texts.LayoutChoice, Texts.LayoutOneLeft), couch.Expect<PadsScreen>().LayoutLabel);
        couch.CheckReadable();
        couch.Capture("20-quem-joga-com-o-que");
        // Com a Steam fechada, o launcher abre a Steam e pede para esperar; nenhuma cópia abre.
        couch.Choose(Texts.OpenGame);
        Assert.Equal(Texts.Error("SteamStarting").What, couch.Expect<ErrorScreen>().What);
        Assert.Equal("steam.exe", Path.GetFileName(Assert.Single(couch.Started).FileName));
        couch.Started.Clear();
        // Steam parada na escolha de conta: também não abre cópia nenhuma.
        couch.Box.Environment.OnlyRunning = "steam.exe";
        couch.Box.Environment.SteamSignedIn = false;
        couch.Choose(Texts.TryAgain);
        couch.WaitUntil(() => couch.Shell.Current is ErrorScreen e && e.What == Texts.Error("SteamSignedOut").What);
        Assert.Equal("steam.exe", Path.GetFileName(Assert.Single(couch.Started).FileName));
        couch.Started.Clear();
        couch.Box.Environment.SteamSignedIn = true;
        couch.Choose(Texts.TryAgain);
        couch.Expect<GameScreen>();
        Assert.Equal(3, couch.Started.Count);
        Assert.Equal(["--split-p=3", "--split-d=gamepad0", "--split-id=1b4e28ba-2fa1-11d2-883f-0016d3cca427"], couch.Started[2].ArgumentList.Take(3));
        // O primeiro ocupa a altura toda; os outros dois dividem.
        var heights = couch.Started.Select(s => int.Parse(s.ArgumentList[3]["--split-h=".Length..], System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(heights[0], heights[1] + heights[2]);
        Assert.DoesNotContain("1b4e28ba", couch.Service.BuildDiagnostics(3), StringComparison.Ordinal);

        // Quando as cópias fecham, o launcher volta sem ninguém pegar o mouse.
        var restored = false;
        var opening = couch.Shell.Current;
        couch.Shell.Restore = () => restored = true;
        Assert.False(restored);
        // Fechar o launcher agora deixaria todo mundo sem controle.
        couch.Window.Close();
        Assert.True(couch.Window.IsVisible);
        Assert.Equal(Texts.Error("AlreadyOpen").What, couch.Expect<ErrorScreen>().What);
        couch.Press(PadButtons.B);
        Assert.Same(opening, couch.Shell.Current);
        couch.CopiesClosed.SetResult();
        couch.WaitUntil(() => restored);
        Assert.NotSame(opening, couch.Expect<GameScreen>());

        // Da segunda vez vai direto.
        couch.Choose(Texts.PlayCoop);
        var pads = couch.Expect<PadsScreen>();
        Assert.NotNull(pads.LayoutLabel);
        // Com quatro só há a grade: o botão some, e o controle continua no outro.
        couch.Choose(Texts.Format(Texts.PlayersCount, 2));
        couch.Choose(Texts.Format(Texts.PlayersCount, 3));
        Assert.Null(pads.LayoutLabel);
        couch.Choose(Texts.Format(Texts.PlayersCount, 4));
        Assert.NotNull(pads.LayoutLabel);
    }
}
