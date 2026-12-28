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
    private readonly string _steam;
    private TimeSpan _now = TimeSpan.FromSeconds(1);

    public Couch(Func<HttpRequestMessage, byte[]?>? internet = null, bool gameInSteam = true, string build = "100", string extraRecipeField = "")
    {
        _steam = Path.Combine(Box.StatePath, "Steam");
        Box.Environment.UserFolder = Box.UserPath;
        File.WriteAllText(CreateParent(Path.Combine(_steam, "steam.exe")), "");
        if (gameInSteam) SetBuild(build);
        Directory.CreateDirectory(Path.Combine(_steam, "steamapps", "common"));
        // A biblioteca aponta para a pasta do jogo falso por nome.
        if (gameInSteam) Directory.Move(Box.GamePath, GamePath);

        var zip = File.ReadAllBytes(Box.Zip(("Pacote/winhttp.dll", "do mod"), ("Pacote/BepInEx/core/a.dll", new string('a', 5000))));
        var hash = FileHash.Compute(new MemoryStream(zip));
        var recipe = RecipeReader.Read(Encoding.UTF8.GetBytes($$"""
            {
              "schemaVersion": 1, "id": "jogo-falso",
              "game": { "name": "Jogo de Teste", "steamAppId": 999, "executable": "Jogo.exe" },
              "mode": "native-splitscreen", "players": { "min": 2, "max": 4 },
              "testedGameBuilds": [], "status": "experimental", "launch": { "kind": "steam" }, {{extraRecipeField}}
              "howToPlay": ["No menu do jogo, escolha tela dividida.", "Cada pessoa aperta A no próprio controle.", "O jogador 1 aperta Start."],
              "packages": [{
                "id": "mod", "source": "thunderstore", "ref": "AutorDoMod/Tela_Dividida_Local/1.0.0", "author": "AutorDoMod",
                "sha256": "{{hash}}", "sizeBytes": {{zip.Length}}, "install": [{ "op": "extract", "from": "Pacote", "to": "." }]
              }]
            }
            """));

        Service = new CoopService(new CoopServiceOptions(Path.Combine(Box.StatePath, "dados"))
        {
            Steam = new SteamLibrary(_steam),
            Recipes = [recipe],
            Downloader = new PackageDownloader(new FakeInternet(internet ?? (_ => zip))),
            Environment = Box.Environment,
            Start = Started.Add,
        });
        Shell = new Shell(Service);
        Window = new ShellWindow(Shell, _pads) { WindowState = WindowState.Normal, Width = 1920, Height = 1080 };
        Shell.CopyText = text =>
        {
            Clipboard = text;
            return Task.CompletedTask;
        };
        Window.Show();
        Shell.Start();
        Settle();
        Window.Poll(_now);
    }

    public Sandbox Box { get; } = new();
    public CoopService Service { get; }
    public Shell Shell { get; }
    public ShellWindow Window { get; }
    public List<ProcessStartInfo> Started { get; } = [];
    public string? Clipboard { get; private set; }
    public string GamePath => Path.Combine(_steam, "steamapps", "common", "Jogo");

    public Button Focused => Window.GetVisualDescendants().OfType<Button>().Single(b => b.IsFocused);

    public void SetBuild(string build) =>
        File.WriteAllText(CreateParent(Path.Combine(_steam, "steamapps", "appmanifest_999.acf")),
            $$"""
            "AppState" { "StateFlags" "4" "installdir" "Jogo" "buildid" "{{build}}" }
            """);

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
        foreach (var direction in new[] { PadButtons.Down, PadButtons.Right, PadButtons.Up, PadButtons.Left, PadButtons.Down })
            for (var i = 0; i < 12; i++)
            {
                if (Focused.Content as string == text) return;
                var before = Focused;
                Press(direction);
                if (Focused == before) break;
            }

        Assert.Fail($"Não dá para chegar em \"{text}\" com o controle. Foco em \"{Focused.Content}\"");
    }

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
        Settle();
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

    private static void Settle()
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
