using System.Diagnostics;
using System.Net;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SofaCoop.App.Screens;
using SofaCoop.App.Services;
using SofaCoop.App.Views;
using SofaCoop.Core;
using SofaCoop.Core.Games;
using SofaCoop.Core.JoyCons;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Integration.Tests;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Steam;
using SofaCoop.Sources;

namespace SofaCoop.App.Tests;

/// <summary>A sala: launcher inteiro, Steam falsa, internet falsa e um controle que o teste aperta.</summary>
internal sealed class Couch : IDisposable
{
    private readonly FakePads _pads = new();

    public TaskCompletionSource CopiesClosed { get; } = new();

    /// <summary>O teste decide como a partida termina.</summary>
    public TaskCompletionSource<PlayEnd> GameEnd { get; private set; } = new();

    /// <summary>A próxima espera ganha um fim novo. A anterior continua valendo para quem já esperava.</summary>
    public TaskCompletionSource<PlayEnd> NextGame() => GameEnd = new TaskCompletionSource<PlayEnd>();
    private readonly string _steam;
    private TimeSpan _now = TimeSpan.FromSeconds(1);

    public Couch(Func<HttpRequestMessage, byte[]?>? internet = null, bool gameInSteam = true, string build = "100", string extraRecipeField = "", string launch = """{ "kind": "steam" }""", string mode = "native-splitscreen", string source = "\"thunderstore\", \"ref\": \"AutorDoMod/Tela_Dividida_Local/1.0.0\"", int maxPlayers = 4, TimeSpan? modTest = null)
    {
        _steam = Path.Combine(Box.StatePath, "Steam");
        Box.Environment.UserFolder = Box.UserPath;
        File.WriteAllText(CreateParent(Path.Combine(_steam, "steam.exe")), "");
        if (gameInSteam) SetBuild(build);
        Directory.CreateDirectory(Path.Combine(_steam, "steamapps", "common"));
        // A biblioteca aponta para a pasta do jogo falso por nome.
        if (gameInSteam) Directory.Move(Box.GamePath, GamePath);

        var zip = File.ReadAllBytes(Box.Zip(("Pacote/winhttp.dll", "do mod"), ("Pacote/BepInEx/core/a.dll", new string('a', 5000))));
        ModPackage = zip;
        var hash = FileHash.Compute(new MemoryStream(zip));
        var recipe = RecipeReader.Read(Encoding.UTF8.GetBytes($$"""
            {
              "schemaVersion": 1, "id": "jogo-falso",
              "game": { "name": "Jogo de Teste", "steamAppId": 999, "executable": "Jogo.exe" },
              "mode": "{{mode}}", "players": { "min": 2, "max": {{maxPlayers}} },
              "testedGameBuilds": [], "status": "experimental", "launch": {{launch}}, {{extraRecipeField}}
              "howToPlay": ["No menu do jogo, escolha tela dividida.", "Cada pessoa aperta A no próprio controle.", "O jogador 1 aperta Start."],
              "packages": [{
                "id": "mod", "source": {{source}}, "author": "AutorDoMod",
                "sha256": "{{hash}}", "sizeBytes": {{zip.Length}}, "install": [{ "op": "extract", "from": "Pacote", "to": "." }]
              }]
            }
            """));

        // Um programa avulso com o mesmo pacote falso: o executável dele é o winhttp.dll do teste, com outro nome.
        var program = File.ReadAllBytes(Box.Zip(("App/Lutas.exe", "programa"), ("App/dados.txt", "x")));
        var free = RecipeReader.Read(Encoding.UTF8.GetBytes($$"""
            {
              "schemaVersion": 1, "id": "lutas", "game": { "name": "Lutas Grátis", "steamAppId": 0, "executable": "Lutas.exe" },
              "mode": "standalone", "screen": "together", "category": "free", "players": { "min": 2, "max": 2 }, "testedGameBuilds": [], "status": "experimental",
              "launch": { "kind": "modLauncher", "path": "Lutas.exe" }, "howToPlay": ["Escolha o modo para dois."],
              "packages": [{
                "id": "programa", "source": "github", "ref": "autora/lutas/v1/lutas.zip", "author": "autora",
                "sha256": "{{FileHash.Compute(new MemoryStream(program))}}", "sizeBytes": {{program.Length}}, "install": [{ "op": "extract", "from": "App", "to": "." }]
              }]
            }
            """));
        Directory.CreateDirectory(Path.Combine(_steam, "appcache", "librarycache", "413150"));

        Service = new CoopService(new CoopServiceOptions(Path.Combine(Box.StatePath, "dados"))
        {
            Steam = new SteamLibrary(_steam),
            Recipes = [recipe, free],
            Games = () => Games,
            Downloader = new PackageDownloader(new FakeInternet(internet ?? (r => r.RequestUri!.Host == "github.com" ? program : zip))),
            Images = new CoverDownloader(new FakeInternet(r =>
            {
                ImagesAsked.Enqueue(r.RequestUri!.AbsoluteUri);
                return Image;
            })),
            Environment = Box.Environment,
            DownloadsFolder = () => Downloads,
            JoyCons = _ => JoyCons,
            InstallPadDriver = file => InstallDriver(file),
            Start = Started.Add,
            Watch = (_, _) => GameEnd.Task.IsCompleted ? NextGame().Task : GameEnd.Task,
            TestCopies = (copies, _, _) =>
            {
                Tested.AddRange(copies.Select(c => c.Start));
                return TestCopies(copies);
            },
            ModTestTimeout = modTest ?? TimeSpan.FromMinutes(1),
            Close = path =>
            {
                Closed.Add(path);
                GameEnd.SetResult(PlayEnd.Closed);
            },
            StartCopies = (copies, _) =>
            {
                Started.AddRange(copies.Select(c => c.Start));
                return Task.FromResult(CopiesClosed.Task);
            },
        });
        Shell = new Shell(Service);
        Window = new ShellWindow(Shell, _pads) { WindowState = WindowState.Normal, Width = 1920, Height = 1080 };
        Window.StopTimer();
        Shell.CopyText = text =>
        {
            Clipboard = text;
            return Task.CompletedTask;
        };
        Shell.ReadClipboard = () => Task.FromResult(Clipboard);
        Window.Show();
        Shell.Start();
        Settle();
        Window.Poll(_now);
    }

    public static IReadOnlyList<GameEntry> Games { get; } =
    [
        new(413150, "Stardew Valley", GameTraits.Local | GameTraits.LocalCoop | GameTraits.OnlineCoop | GameTraits.FullPad, 900_000, 98),
        new(620, "Portal 2", GameTraits.Local | GameTraits.LocalCoop | GameTraits.PartialPad, 400_000, 98),
        new(892970, "Valheim", GameTraits.OnlineCoop, 500_000, 94),
        new(291550, "Brawlhalla", GameTraits.Local | GameTraits.LocalVersus | GameTraits.Free | GameTraits.FullPad, 300_000, 80),
        .. Enumerable.Range(1, 60).Select(i => new GameEntry((uint)i, $"Jogo de festa com um nome comprido demais para caber numa linha só, volume {i}", GameTraits.Local, i, 50)),
    ];

    /// <summary>A pasta de downloads da pessoa.</summary>
    public string Downloads => Path.Combine(Box.UserPath, "Downloads");

    public byte[] ModPackage { get; }

    public Sandbox Box { get; } = new();

    public FakeJoyCons JoyCons { get; } = new();

    /// <summary>O instalador do componente dos Joy-Cons. O teste não instala nada de verdade.</summary>
    public Func<string, Task> InstallDriver { get; set; } = _ => Task.CompletedTask;

    /// <summary>O que o servidor de imagens responde. Nulo é "não existe".</summary>
    public byte[]? Image { get; set; }
    public System.Collections.Concurrent.ConcurrentQueue<string> ImagesAsked { get; } = [];
    public CoopService Service { get; }
    public Shell Shell { get; private set; }
    public ShellWindow Window { get; private set; }
    public List<ProcessStartInfo> Started { get; } = [];

    /// <summary>As cópias que o teste automático abriu.</summary>
    public List<ProcessStartInfo> Tested { get; } = [];

    /// <summary>O que o teste automático acha nas cópias.</summary>
    public Func<IReadOnlyList<GameCopy>, Task<SelfTestEnd>> TestCopies { get; set; } = _ => Task.FromResult(SelfTestEnd.Passed);

    /// <summary>Jogos que o launcher teve de encerrar.</summary>
    public List<string> Closed { get; } = [];
    public string? Clipboard { get; set; }
    public string GamePath => Path.Combine(_steam, "steamapps", "common", "Jogo");

    public Button Focused => Window.GetVisualDescendants().OfType<Button>().Single(b => b.IsFocused);

    public void SetBuild(string build) =>
        File.WriteAllText(CreateParent(Path.Combine(_steam, "steamapps", "appmanifest_999.acf")),
            $$"""
            "AppState" { "StateFlags" "4" "installdir" "Jogo" "buildid" "{{build}}" }
            """);

    /// <summary>Troca o launcher inteiro por outro, com o mesmo controle de mentira.</summary>
    public void UseReal(Shell shell)
    {
        Window.Close();
        Shell = shell;
        Window = new ShellWindow(shell, _pads) { WindowState = WindowState.Normal, Width = 1920, Height = 1080 };
        Window.StopTimer();
        Window.Show();
        Settle();
        Window.Poll(_now);
    }

    public void Connect(int count) => _pads.Count = count;

    /// <summary>Aperta e solta um botão no controle 1, como uma pessoa faria.</summary>
    public void Press(PadButtons button)
    {
        _pads.Buttons = button;
        Tick();
        _pads.Buttons = PadButtons.None;
        Tick();
        Settle();
    }

    /// <summary>Anda até o botão com este texto usando só o direcional.</summary>
    public void MoveTo(string text)
    {
        var seen = new HashSet<Button>();
        for (var steps = 0; steps < 40; steps++)
        {
            if (Focused.Content as string == text) return;
            var target = Window.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && b.Content as string == text);
            if (target is null) break;
            // Como uma pessoa: vai na direção em que falta mais; se não anda ou voltou ao mesmo lugar, tenta a outra.
            var delta = target.TranslatePoint(Middle(target), Window)!.Value - Focused.TranslatePoint(Middle(Focused), Window)!.Value;
            var across = delta.X > 0 ? PadButtons.Right : PadButtons.Left;
            var along = delta.Y > 0 ? PadButtons.Down : PadButtons.Up;
            var before = Focused;
            foreach (var direction in Math.Abs(delta.X) > Math.Abs(delta.Y) && seen.Add(before) ? new[] { across, along } : [along, across])
            {
                if (Focused == before) Press(direction);
            }

            if (Focused == before) break;
        }

        Assert.Fail($"Não dá para chegar em \"{text}\" com o controle. Foco em \"{Focused.Content}\"");
    }

    private static Point Middle(Button button) => new(button.Bounds.Width / 2, button.Bounds.Height / 2);

    public void Choose(string text)
    {
        MoveTo(text);
        Press(PadButtons.A);
    }

    public T Expect<T>() where T : Screen
    {
        WaitUntil(() => Shell.Current is T);
        return (T)Shell.Current;
    }

    public void WaitUntil(Func<bool> condition)
    {
        var limit = Stopwatch.StartNew();
        while (!condition() && limit.Elapsed < TimeSpan.FromSeconds(15))
        {
            Settle();
            Thread.Sleep(5);
        }

        Settle();
        Assert.True(condition(), $"Parou em {Shell.Current.GetType().Name} {(Shell.Current as ErrorScreen)?.What}");
    }

    public void Capture(string name)
    {
        // Espera o fundo terminar de trocar.
        for (var end = Stopwatch.StartNew(); end.ElapsedMilliseconds < 450; Thread.Sleep(15)) Settle();
        var folder = Environment.GetEnvironmentVariable("SOFACOOP_CAPTURAS");
        using var frame = Window.CaptureRenderedFrame() ?? throw new InvalidOperationException("sem quadro");
        Assert.Equal(1920, frame.PixelSize.Width);
        Assert.Equal(1080, frame.PixelSize.Height);
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
    }

    /// <summary>Todo texto visível tem pelo menos 24 px, e nada fica cortado para fora da tela.</summary>
    public void CheckReadable()
    {
        foreach (var text in Window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)))
        {
            Assert.True(text.FontSize >= 24, $"\"{text.Text}\" tem {text.FontSize} px");
            if (text.FindAncestorOfType<ScrollViewer>() is not null) continue;
            var corner = text.TranslatePoint(new Point(text.Bounds.Width, text.Bounds.Height), Window)!.Value;
            Assert.True(corner.X <= 1921 && corner.Y <= 1081, $"\"{text.Text}\" sai da tela em {corner}");
        }

        // O palco tem 20 px de folga para o anel de foco. Botão fora dele aparece cortado.
        var stage = Window.FindControl<ContentControl>("Stage")!;
        foreach (var button in stage.GetVisualDescendants().OfType<Button>().Where(b => b.FindAncestorOfType<ScrollViewer>() is null))
        {
            var start = button.TranslatePoint(default, stage)!.Value;
            var end = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), stage)!.Value;
            Assert.True(start.X >= 0 && start.Y >= 0 && end.X <= stage.Bounds.Width && end.Y <= stage.Bounds.Height, $"botão \"{button.Content}\" sai da tela: {start} a {end}");
        }

        Assert.NotNull(Focused);
    }

    public void Dispose()
    {
        Window.Close();
        if (Directory.Exists(GamePath)) Directory.Move(GamePath, Box.GamePath);
        Box.Dispose();
    }

    private void Tick()
    {
        _now += TimeSpan.FromMilliseconds(16);
        Window.Poll(_now);
        Dispatcher.UIThread.RunJobs();
    }

    internal static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static string CreateParent(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    internal sealed class FakeJoyCons : IJoyConHub
    {
        public JoyConStatus Status { get; set; } = new(true, true, [], []);
        public bool Searching { get; set; }
        public bool InFront { get; set; }

        public Task ForgetStaleAsync()
        {
            Status = Status with { Stale = false };
            return Task.CompletedTask;
        }

        public void Tick()
        {
        }

        public void Regroup() => Status = Status with { Players = [], Waiting = [.. Status.Players.Select(p => p.Side)] };
    }

    private sealed class FakePads : IPadReader
    {
        public int Count { get; set; } = 1;
        public PadButtons Buttons { get; set; }

        public IReadOnlyList<PadState> Read() =>
            Enumerable.Range(0, Count).Select(i => new PadState(i, i == 0 ? Buttons : PadButtons.None, 0, 0)).ToList();
    }

    private sealed class FakeInternet(Func<HttpRequestMessage, byte[]?> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request) is { } body
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
