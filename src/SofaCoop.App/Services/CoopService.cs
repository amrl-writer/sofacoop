using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using SofaCoop.Core;
using SofaCoop.Core.Games;
using SofaCoop.Core.Install;
using SofaCoop.Core.JoyCons;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Diagnostics;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;
using SofaCoop.Platform.JoyCons;
using SofaCoop.Platform.Steam;
using SofaCoop.Sources;

namespace SofaCoop.App.Services;

/// <param name="Game">Nulo quando o jogo não foi encontrado.</param>
/// <param name="Installed">Nulo quando o coop não está instalado.</param>
public sealed record GameStatus(Recipe Recipe, InstalledGame? Game, InstallRecord? Installed, BuildCompatibility Build);

/// <summary>O site do mod só deixa a própria pessoa baixar.</summary>
public sealed class ManualDownloadException(RecipePackage package) : Exception($"{package.Id}: precisa ser baixado pela pessoa")
{
    public RecipePackage Package { get; } = package;
}

public sealed class GameNotReadyException() : Exception("O jogo está baixando ou atualizando na Steam.");

/// <param name="Mod">O que o registro do mod conta sobre esta partida.</param>
/// <param name="KeepWaiting">Para continuar esperando um jogo que não abriu no prazo.</param>
/// <param name="SavesReturned">Quantos saves o jogo apagou e o launcher pôs de volta.</param>
/// <param name="OriginalChanged">Com uma pasta por pessoa, o jogo da Steam não devia mudar durante a partida.</param>
public sealed record PlayResult(PlayEnd End, ModHealth Mod, Func<Task<PlayResult>>? KeepWaiting = null, int SavesReturned = 0, bool OriginalChanged = false);

/// <summary>O que muda entre o programa de verdade e os testes.</summary>
public sealed record CoopServiceOptions(string DataFolder)
{
    public SteamLibrary Steam { get; init; } = SteamLibrary.Detect();
    public IReadOnlyList<Recipe> Recipes { get; init; } = Catalog.Load();
    public Func<IReadOnlyList<GameEntry>> Games { get; init; } = Catalog.LoadGames;
    public PackageDownloader Downloader { get; init; } = new();
    public CoverDownloader Images { get; init; } = new();
    public InstallEnvironment Environment { get; init; } = new();
    public Action<ProcessStartInfo> Start { get; init; } = GameLauncher.Start;
    public Func<IReadOnlyList<GameCopy>, Func<IReadOnlyList<PadState>>, Task<Task>> StartCopies { get; init; } = InstanceLauncher.StartAsync;

    public Func<IReadOnlyList<GameCopy>, SelfTest, Action<string>, Task<SelfTestEnd>> TestCopies { get; init; } = InstanceLauncher.TestAsync;

    /// <summary>Encerra o jogo que o teste automático abriu e que não fechou sozinho.</summary>
    public Action<string> Close { get; init; } = GameLauncher.Close;

    /// <summary>Quanto o teste que vem no mod pode demorar.</summary>
    public TimeSpan ModTestTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Só o programa de verdade mexe com o Bluetooth.</summary>
    public Func<CoopService, IJoyConHub> JoyCons { get; init; } = _ => new NoJoyCons();

    /// <summary>Onde o navegador da pessoa guarda o que ela baixa.</summary>
    public Func<string?> DownloadsFolder { get; init; } = UserFolders.Downloads;

    /// <summary>Quantos controles de Xbox o SofaCoop está mostrando ao Windows.</summary>
    public Func<int> OwnPads { get; init; } = () => 0;

    /// <summary>Recebe o instalador já baixado.</summary>
    public Func<string, Task> InstallPadDriver { get; init; } = path => PadDriver.InstallAsync(path);

    /// <summary>Recebe a pergunta "o jogo está aberto?" e termina quando ele fechar.</summary>
    public Func<Func<bool>, TimeSpan, Task<PlayEnd>> Watch { get; init; } = (isRunning, timeout) => new GameWatcher(isRunning) { OpenTimeout = timeout }.WaitAsync();
}

public sealed class CoopService
{
    /// <summary>Inclui a Steam abrir, entrar na conta e conferir a nuvem.</summary>
    private static readonly TimeSpan SteamTimeout = TimeSpan.FromMinutes(3);

    /// <summary>Programa avulso o próprio launcher abre: se não apareceu logo, não abriu.</summary>
    private static readonly TimeSpan ProgramTimeout = TimeSpan.FromSeconds(10);

    /// <summary>O Windows ainda liga o componente depois de o instalador terminar.</summary>
    private static readonly TimeSpan DriverTimeout = TimeSpan.FromSeconds(20);

    private const int LogTailLines = 150;
    private const int MaxProblemLines = 20;

    /// <summary>Onde cada carregador de mods escreve o que aconteceu.</summary>
    private static readonly string[] ModLogs = ["BepInEx/LogOutput.log", "MelonLoader/Latest.log"];

    private readonly CoopServiceOptions _options;
    private readonly string _settingsPath;
    private readonly Lazy<GameCatalog> _games;
    private readonly Lazy<IReadOnlySet<uint>> _known;

    public CoopService(CoopServiceOptions options)
    {
        _options = options;
        _settingsPath = Path.Combine(options.DataFolder, "settings.json");
        Settings = AppSettings.Load(_settingsPath);
        Log = new FileLog(Path.Combine(options.DataFolder, "logs"));
        _known = new Lazy<IReadOnlySet<uint>>(options.Steam.KnownApps);
        Covers = new CoverStore(options.Steam.SteamFolder, Path.Combine(options.DataFolder, "covers"), options.Images, Log);
        _games = new Lazy<GameCatalog>(() => new GameCatalog(options.Recipes, options.Games(), _known.Value));
        JoyCons = options.JoyCons(this);
    }

    public static string Version => typeof(CoopService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>As cópias recebem os controles por aqui: fechar o launcher deixaria todo mundo parado.</summary>
    public bool CopiesOpen { get; private set; }

    public string DataFolder => _options.DataFolder;

    public AppSettings Settings { get; }

    public FileLog Log { get; }

    public IReadOnlyList<Recipe> Recipes => _options.Recipes;

    /// <summary>Montado na primeira vez que alguém usa. Seguro entre threads.</summary>
    public GameCatalog Games => _games.Value;

    public CoverStore Covers { get; }

    public IJoyConHub JoyCons { get; }

    public Func<int> OwnPads => _options.OwnPads;

    public string? SteamFolder => _options.Steam.SteamFolder;

    public void RememberJoyCon(string id)
    {
        if (Settings.JoyCons.Add(id)) SaveSettings();
    }

    /// <summary>Instala o componente que mostra os Joy-Cons aos jogos. O Windows pede a permissão.</summary>
    public async Task InstallPadDriverAsync(Action<InstallProgress> report, CancellationToken cancellation)
    {
        report(new InstallProgress(InstallStage.Downloading, 0));
        var file = Path.Combine(_options.DataFolder, "downloads", PadDriver.FileName);
        await FetchAsync(PadDriver.Address, file, PadDriver.Sha256, PadDriver.SizeBytes, new Relay(f => report(new InstallProgress(InstallStage.Downloading, f))), cancellation).ConfigureAwait(true);
        report(new InstallProgress(InstallStage.Installing, 1));
        await _options.InstallPadDriver(file).ConfigureAwait(true);
        for (var clock = Stopwatch.StartNew(); !JoyCons.Status.Ready;)
        {
            if (clock.Elapsed > DriverTimeout) throw new DriverException(DriverFailure.DriverNeedsRestart, "instalado, mas não respondeu");
            await Task.Delay(300, CancellationToken.None).ConfigureAwait(true);
        }

        Log.Write("ViGEmBus instalado");
    }

    public void SaveSettings() => Settings.Save(_settingsPath);

    /// <summary>A Steam daqui conhece o jogo, instalado ou não.</summary>
    public bool IsKnown(uint appId) => _known.Value.Contains(appId);

    public bool IsInSteam(uint appId) => _options.Steam.Find(appId) is { FullyInstalled: true };

    public GameStatus GetStatus(Recipe recipe)
    {
        if (recipe.Mode == CoopMode.Standalone)
        {
            var home = new InstalledGame(0, Path.Combine(_options.DataFolder, "apps", recipe.Id), null, true);
            return new GameStatus(recipe, home, Directory.Exists(home.Folder) ? InstallerFor(home).Installed : null, BuildCompatibility.Unknown);
        }

        var game = Settings.GameFolders.TryGetValue(recipe.Game.SteamAppId, out var folder) && Directory.Exists(folder)
            ? SteamLibrary.FromFolder(folder, recipe.Game.SteamAppId)
            : _options.Steam.Find(recipe.Game.SteamAppId);
        if (game is null) return new GameStatus(recipe, null, null, BuildCompatibility.Unknown);
        var installed = CopiesOf(recipe, game) is { } copies ? copies.Installed : InstallerFor(game).Installed;
        return new GameStatus(recipe, game, installed, GameBuildCheck.Evaluate(recipe, game.Build, installed?.GameBuild));
    }

    /// <summary>Resolve instalações interrompidas. Devolve verdadeiro se desfez ou terminou alguma.</summary>
    public bool RecoverAll()
    {
        var changed = false;
        InstallException? failure = null;
        foreach (var recipe in Recipes)
        {
            if (GetStatus(recipe).Game is not { } game || !Directory.Exists(game.Folder) || !InstallerFor(game).NeedsRecovery) continue;
            try
            {
                var result = InstallerFor(game).Recover();
                Log.Write($"{recipe.Id}: recuperação = {result}");
                changed = true;
            }
            catch (InstallException ex)
            {
                // Um jogo que não dá para arrumar agora não impede de arrumar os outros.
                Log.Write($"{recipe.Id}: recuperação falhou = {ex.Failure}");
                failure ??= ex;
            }
        }

        foreach (var recipe in Recipes)
        {
            CleanOldCopies(recipe);
            CleanOldIsolation(recipe);
            FinishOldSession(recipe);
        }

        return failure is null ? changed : throw failure;
    }

    private void CleanOldCopies(Recipe recipe)
    {
        if (recipe.Launch.Copies is null || GetStatus(recipe).Game is not { } game || !Directory.Exists(game.Folder)) return;
        try
        {
            CopiesOf(recipe, game)!.CleanUp();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InstallException)
        {
            Log.Write($"{recipe.Id}: sobra de uma montagem ficou no disco ({ex.GetType().Name})");
        }
    }

    /// <summary>Uma queda de energia deixa a DLL de isolamento na pasta do jogo. Sozinha ela não faz nada.</summary>
    private void CleanOldIsolation(Recipe recipe)
    {
        if (recipe.Launch.Kind != LaunchKind.MultiInstance || GetStatus(recipe).Game is not { } game || !Directory.Exists(game.Folder)) return;
        if (IsRunning(recipe, game)) return;
        try
        {
            if (CopiesOf(recipe, game) is { } copies)
                foreach (var player in Enumerable.Range(1, recipe.Players.Max)) InstanceLauncher.CleanUp(Path.Combine(copies.FolderOf(player), recipe.Game.Executable.Value));
            else InstanceLauncher.CleanUp(new GameFolder(game.Folder).Resolve(recipe.Game.Executable));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"{recipe.Id}: a DLL de isolamento ficou na pasta ({ex.GetType().Name})");
        }
    }

    /// <summary>O launcher fechou antes do jogo na última partida.</summary>
    private void FinishOldSession(Recipe recipe)
    {
        if (SavesOf(recipe).Count == 0 || GetStatus(recipe).Game is not { } game || !Directory.Exists(game.Folder) || !InstallerFor(game, recipe).HasOpenSession) return;
        // Ainda aberto: a próxima partida ou a próxima abertura do launcher resolve.
        if (IsRunning(recipe, game)) return;
        ReturnSaves(recipe, game);
    }

    public static IReadOnlyList<BackupPathOperation> SavesOf(Recipe recipe) => GameCopies.SavesOf(recipe, [.. recipe.Prepare.Concat(recipe.Packages.SelectMany(p => p.Install)).OfType<BackupPathOperation>().Distinct()]);

    private string UsersFolder => Path.Combine(_options.DataFolder, "jogadores");

    /// <summary>Nulo quando o mod vai na própria pasta do jogo.</summary>
    private GameCopies? CopiesOf(Recipe recipe, InstalledGame game, string? users = null) => recipe.Launch.Copies is null ? null : new GameCopies(recipe, game, users ?? UsersFolder, _options.Environment);

    /// <summary>O jogo, ou qualquer cópia dele.</summary>
    private bool IsRunning(Recipe recipe, InstalledGame game) =>
        _options.Environment.IsRunning(new GameFolder(game.Folder).Resolve(recipe.Game.Executable)) || CopiesOf(recipe, game) is { IsRunning: true };

    public bool HasSaveCopies(GameStatus status) => status.Game is { } game && Directory.Exists(game.Folder) && SavesOf(status.Recipe).Count > 0 && InstallerFor(game, status.Recipe).HasSaveCopies;

    public Task<IReadOnlyList<SaveCopy>> ListSavesAsync(GameStatus status) => Task.Run(() => InstallerFor(status.Game!, status.Recipe).ListSaves(SavesOf(status.Recipe)));

    public async Task RestoreSaveAsync(GameStatus status, SaveCopy copy)
    {
        if (CopiesOf(status.Recipe, status.Game!) is { IsRunning: true }) throw new InstallException(InstallFailure.GameRunning);
        await Task.Run(() => InstallerFor(status.Game!, status.Recipe).RestoreSave(SavesOf(status.Recipe), copy.Id)).ConfigureAwait(false);
        Log.Write($"{status.Recipe.Id}: save trocado pela cópia {copy.Id}");
    }

    /// <summary>Sem a cópia dos saves, o jogo não abre.</summary>
    private async Task GuardSavesAsync(GameStatus status)
    {
        var saves = SavesOf(status.Recipe);
        if (saves.Count == 0) return;
        var returned = await Task.Run(() => InstallerFor(status.Game!, status.Recipe).BeginSession(saves)).ConfigureAwait(true);
        Log.Write($"{status.Recipe.Id}: saves guardados antes de abrir; de volta da partida anterior {returned}");
    }

    private int ReturnSaves(Recipe recipe, InstalledGame game, bool everything = false)
    {
        try
        {
            var returned = InstallerFor(game, recipe).EndSession(SavesOf(recipe), everything);
            if (returned > 0) Log.Write($"{recipe.Id}: {returned} saves apagados pelo jogo voltaram");
            return returned;
        }
        catch (Exception ex) when (ex is InstallException or UnsafePathException)
        {
            // Continua pendente: tenta de novo na próxima abertura.
            Log.Write($"{recipe.Id}: saves não voltaram ({ex.GetType().Name} {(ex as InstallException)?.Failure})");
            return 0;
        }
    }

    /// <summary>Confere o que dá para conferir antes de gastar a internet da pessoa.</summary>
    public static void CheckBeforeDownload(GameStatus status)
    {
        if (status.Recipe.Mode == CoopMode.Standalone) return;
        if (!status.Game!.FullyInstalled) throw new GameNotReadyException();
        var problems = InstallPlanner.CheckGame(status.Recipe, new GameFolder(status.Game.Folder));
        if (problems.Count > 0) throw new PlanException(problems);
    }

    public async Task InstallAsync(GameStatus status, IProgress<InstallProgress> progress, CancellationToken cancellation)
    {
        CheckBeforeDownload(status);
        if (await Task.Run(() => FindManual(status.Recipe), cancellation).ConfigureAwait(false) is { } manual) throw new ManualDownloadException(manual);
        var recipe = status.Recipe;
        Log.Write($"{recipe.Id}: instalando, build {status.Game!.Build ?? "?"}");
        var packages = new Dictionary<string, IPackageContents>();
        try
        {
            var total = recipe.Packages.Sum(p => p.SizeBytes);
            long done = 0;
            foreach (var package in recipe.Packages)
            {
                var before = done;
                var file = await FetchAsync(package, new Relay(p => progress.Report(new(InstallStage.Downloading, (before + (p * package.SizeBytes)) / total))), cancellation).ConfigureAwait(false);
                packages[package.Id] = ZipPackage.OpenAny(file, package.Sha256, ArchiveLimits.Default);
                done += package.SizeBytes;
            }

            cancellation.ThrowIfCancellationRequested();
            progress.Report(new(InstallStage.Installing, 0));
            await Task.Run(() =>
            {
                if (recipe.Mode == CoopMode.Standalone && !Directory.Exists(status.Game.Folder))
                {
                    Directory.CreateDirectory(status.Game.Folder);
                    // Alguém apagou a pasta à mão: o registro antigo não vale mais.
                    var orphan = InstallerFor(status.Game);
                    if (orphan.NeedsRecovery) orphan.Recover();
                    if (orphan.Installed is not null) orphan.Uninstall(RestoreMode.KeepChanged);
                }

                if (CopiesOf(recipe, status.Game) is { } copies)
                {
                    copies.Build(packages, new Relay(p => progress.Report(new(InstallStage.Installing, p))));
                    return;
                }

                var folder = new GameFolder(status.Game.Folder);
                var plan = InstallPlanner.Create(recipe, packages, folder);
                InstallerFor(status.Game).Install(plan, packages, status.Game.Build, new Relay(p => progress.Report(new(InstallStage.Installing, p))));
            }, CancellationToken.None).ConfigureAwait(false);
            Log.Write($"{recipe.Id}: instalado");
        }
        finally
        {
            foreach (var package in packages.Values.OfType<IDisposable>()) package.Dispose();
        }
    }

    public Task<IReadOnlyList<string>> FindChangesAsync(GameStatus status) => Task.Run(() => status.Recipe.Launch.Copies is null ? InstallerFor(status.Game!).FindChanges() : []);

    public async Task<RestoreReport> RestoreAsync(GameStatus status, RestoreMode mode)
    {
        var report = await Task.Run(() =>
        {
            if (CopiesOf(status.Recipe, status.Game!) is { } copies)
            {
                copies.Remove();
                return new RestoreReport([], [], "");
            }

            var done = InstallerFor(status.Game!).Uninstall(mode);
            CleanOldIsolation(status.Recipe);
            return done;
        }).ConfigureAwait(false);
        Log.Write($"{status.Recipe.Id}: voltou ao original; mantidos {report.Kept.Count}, guardados {report.SetAside.Count}");
        return report;
    }

    /// <summary>A divisão da tela escolhida ou, sem escolha, a que já está na configuração do mod.</summary>
    public SplitLayout GetLayout(GameStatus status)
    {
        if (Settings.Layouts.TryGetValue(status.Recipe.Id, out var chosen)) return chosen;
        if (status.Recipe.Launch.Layout is not { } setting || status.Game is null) return SplitLayout.Standard;
        try
        {
            return GameLauncher.ReadLayout(setting, new GameFolder(status.Game.Folder));
        }
        catch (Exception ex) when (IsConfigProblem(ex))
        {
            return SplitLayout.Standard;
        }
    }

    private static bool IsConfigProblem(Exception ex) => ex is IOException or UnauthorizedAccessException or FormatException or UnsafeLinkException;

    /// <returns>Uma tarefa que termina quando o jogo fechar, ou quando ele não abrir no prazo.</returns>
    public async Task<Task<PlayResult>> PlayAsync(GameStatus status)
    {
        var (executable, started) = await OpenAsync(status).ConfigureAwait(true);
        return Follow();

        Task<PlayResult> Follow()
        {
            var program = status.Recipe.Mode == CoopMode.Standalone;
            var end = _options.Watch(() => _options.Environment.IsRunning(executable), program ? ProgramTimeout : SteamTimeout);
            return FinishAsync(status, end, started, program ? null : Follow);
        }
    }

    private async Task<(string Executable, DateTime Started)> OpenAsync(GameStatus status, IReadOnlyList<string>? extra = null)
    {
        var executable = new GameFolder(status.Game!.Folder).Resolve(status.Recipe.Game.Executable);
        if (_options.Environment.IsRunning(executable)) throw new LaunchException(LaunchFailure.AlreadyOpen);
        if (status.Recipe.Launch.Kind == LaunchKind.Steam)
        {
            if (!status.Game.FullyInstalled) throw new GameNotReadyException();
            // Fechada, ela abre junto com o jogo. Aberta e sem conta, o pedido de abrir se perde.
            if (IsSteamOpen() && !_options.Environment.IsSteamSignedIn) EnsureSteamIsOpen();
        }

        var info = GameLauncher.Prepare(status.Recipe, new GameFolder(status.Game!.Folder), status.Installed!, _options.Steam.SteamFolder, extra);
        if (status.Recipe.Launch.Layout is { } setting && Settings.Layouts.TryGetValue(status.Recipe.Id, out var layout))
        {
            try
            {
                GameLauncher.WriteLayout(setting, new GameFolder(status.Game.Folder), layout);
            }
            catch (Exception ex) when (IsConfigProblem(ex))
            {
                // A divisão errada não impede de jogar.
                Log.Write($"{status.Recipe.Id}: divisão da tela não foi gravada ({ex.GetType().Name})");
            }
        }

        await GuardSavesAsync(status).ConfigureAwait(true);
        Log.Write($"{status.Recipe.Id}: abrindo {Path.GetFileName(info.FileName)}");
        var started = DateTime.UtcNow;
        _options.Start(info);
        return (executable, started);
    }

    /// <summary>O que o teste automático achou neste computador, com esta versão do jogo, do mod e do launcher. Nulo se não rodou.</summary>
    public SelfTestEnd? FindSelfTest(GameStatus status) =>
        Settings.SelfTests.GetValueOrDefault(status.Recipe.Id) is { } saved && saved.Split(' ') is [var end, var tested] && tested == DescribeTested(status) && Enum.TryParse<SelfTestEnd>(end, out var result) ? result : null;

    /// <summary>Há um teste para rodar antes de jogar.</summary>
    public bool NeedsSelfTest(GameStatus status) => status is { Recipe.Launch.SelfTest: not null, Installed: not null, Game: not null } && !_couldNotTest.Contains(status.Recipe.Id) && FindSelfTest(status) is null;

    /// <summary>O jogo não abriu no teste. Até o launcher fechar, a pessoa pode tentar jogar direto.</summary>
    private readonly HashSet<string> _couldNotTest = [];

    private static string DescribeTested(GameStatus status)
    {
        var (recipe, test) = (status.Recipe, status.Recipe.Launch.SelfTest);
        // Jogo em pasta apontada à mão não tem número de versão.
        var executable = new FileInfo(new GameFolder(status.Game!.Folder).Resolve(recipe.Game.Executable));
        var parts = recipe.Packages.Select(p => p.Sha256).Concat(test is null ? [] : test.Arguments.Concat(test.Expect).Concat(test.Probe.Select(b => b.ToString())).Append($"{test.Wake}"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{Version}|{status.Game!.Build}|{(executable.Exists ? executable.LastWriteTimeUtc.Ticks : 0)}|{string.Join('|', parts)}")));
    }

    /// <summary>Abre o jogo, testa o coop sem ninguém mexer, fecha e, se reprovou, volta ao original (ADR 0020).</summary>
    /// <returns>Nulo quando o jogo não abriu no prazo: não diz nada sobre o mod.</returns>
    public async Task<SelfTestEnd?> SelfTestAsync(GameStatus status, ScreenArea screen)
    {
        var recipe = status.Recipe;
        Log.Write($"{recipe.Id}: teste automático");
        var end = recipe.Launch.Kind == LaunchKind.MultiInstance ? await TestCopiesAsync(status, screen).ConfigureAwait(true) : await TestModAsync(status).ConfigureAwait(true);
        Log.Write($"{recipe.Id}: teste automático terminou em {end?.ToString() ?? "não abriu"}");
        if (end is null)
        {
            _couldNotTest.Add(recipe.Id);
            return null;
        }

        if (end is SelfTestEnd.Passed or SelfTestEnd.Unclear) Settings.SelfTests[recipe.Id] = $"{end} {DescribeTested(status)}";
        else
        {
            Settings.SelfTests.Remove(recipe.Id);
            if (end != SelfTestEnd.GameChanged) await RestoreAsync(status, RestoreMode.SetAsideChanged).ConfigureAwait(true);
        }

        SaveSettings();
        return end;
    }

    private async Task<SelfTestEnd?> TestCopiesAsync(GameStatus status, ScreenArea screen)
    {
        // Pastas de usuário só do teste: ele aperta botões sem saber o que há na tela, e não pode chegar perto de um save.
        var users = Path.Combine(_options.DataFolder, "teste");
        await Task.Run(() => DeleteTestUsers(users)).ConfigureAwait(false);
        try
        {
            var pads = Enumerable.Range(0, status.Recipe.Players.Min).Select(i => new PadState(i, PadButtons.None, 0, 0)).ToList();
            var copies = await PrepareCopiesAsync(status, InstanceArguments.AssignDevices(pads, pads.Count), screen, users).ConfigureAwait(false);
            CopiesOpen = true;
            var end = await _options.TestCopies(copies, status.Recipe.Launch.SelfTest!, Log.Write).ConfigureAwait(false);
            if (!await Task.Run(() => OriginalChanged(status)).ConfigureAwait(false)) return end;
            Log.Write($"{status.Recipe.Id}: o jogo da Steam mudou durante o teste");
            return end == SelfTestEnd.Leaked ? end : SelfTestEnd.GameChanged;
        }
        finally
        {
            CopiesOpen = false;
            DeleteTestUsers(users);
        }
    }

    private void DeleteTestUsers(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A placa de vídeo ainda segura o cache dela. O próximo teste apaga.
            Log.Write($"a pasta do teste ficou ({ex.GetType().Name})");
        }
    }

    private async Task<SelfTestEnd?> TestModAsync(GameStatus status)
    {
        var test = status.Recipe.Launch.SelfTest!;
        var (executable, started) = await OpenAsync(status, test.Arguments).ConfigureAwait(false);
        var watching = _options.Watch(() => _options.Environment.IsRunning(executable), SteamTimeout);
        try
        {
            if (await watching.WaitAsync(_options.ModTestTimeout).ConfigureAwait(false) == PlayEnd.NeverOpened) return null;
        }
        catch (TimeoutException)
        {
            Log.Write($"{status.Recipe.Id}: o teste do mod não terminou no prazo");
            await Task.Run(() => _options.Close(executable)).ConfigureAwait(false);
            try
            {
                await watching.WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // Não deu para encerrar: só a pessoa fecha. Os saves ficam guardados até lá.
                throw new LaunchException(LaunchFailure.AlreadyOpen);
            }
        }

        // Este teste usa o save de verdade. Ninguém jogou, então o de antes volta inteiro.
        await Task.Run(() => ReturnSaves(status.Recipe, status.Game!, everything: true)).ConfigureAwait(false);
        // O carregador escreve assim que o jogo abre. Sem registro novo, ele não carregou.
        if (FindModLog(status) is not { } path || !File.Exists(path) || File.GetLastWriteTimeUtc(path) < started) return SelfTestEnd.ModFailed;
        List<string> lines;
        try
        {
            lines = [.. ReadShared(path)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SelfTestEnd.Unclear;
        }

        var missing = test.Expect.Where(e => !lines.Any(l => l.Contains(e, StringComparison.Ordinal))).ToList();
        foreach (var text in missing) Log.Write($"{status.Recipe.Id}: o teste do mod não disse \"{text}\"");
        if (missing.Count == 0) return SelfTestEnd.Passed;
        // O último texto é o do fim do teste. Sem ele, o jogo foi fechado antes ou demorou: não é culpa do mod.
        return !missing.Contains(test.Expect[^1]) || ModLog.Check(lines) == ModHealth.Broken ? SelfTestEnd.ModFailed : SelfTestEnd.Unclear;
    }

    private async Task<PlayResult> FinishAsync(GameStatus status, Task<PlayEnd> end, DateTime started, Func<Task<PlayResult>>? keepWaiting = null)
    {
        var how = await end.ConfigureAwait(false);
        // Sem abrir, nada mudou. Se ele abrir depois do prazo, quem continua esperando trata do fim.
        var result = how == PlayEnd.NeverOpened
            ? new PlayResult(how, ModHealth.Unknown, keepWaiting)
            : new PlayResult(how, CheckMod(status, started), SavesReturned: await Task.Run(() => ReturnSaves(status.Recipe, status.Game!)).ConfigureAwait(false), OriginalChanged: await Task.Run(() => OriginalChanged(status)).ConfigureAwait(false));
        if (result.OriginalChanged) Log.Write($"{status.Recipe.Id}: o jogo da Steam mudou durante a partida");
        Log.Write($"{status.Recipe.Id}: {result.End}, mod {result.Mod}");
        return result;
    }

    private bool OriginalChanged(GameStatus status)
    {
        try
        {
            return CopiesOf(status.Recipe, status.Game!) is { OriginalChanged: true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UnsafeLinkException)
        {
            return false;
        }
    }

    private ModHealth CheckMod(GameStatus status, DateTime started)
    {
        if (FindModLog(status) is not { } path) return ModHealth.Unknown;
        try
        {
            // Registro de uma partida antiga não conta.
            return !File.Exists(path) || File.GetLastWriteTimeUtc(path) < started ? ModHealth.NotLoaded : ModLog.Check(ReadShared(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ModHealth.Unknown;
        }
    }

    /// <summary>Onde o carregador que esta receita instalou escreve. Nulo quando ela não instala nenhum.</summary>
    private string? FindModLog(GameStatus status)
    {
        var name = Array.Find(ModLogs, n => status.Installed!.Files.Any(f => f.Path.StartsWith(n[..(n.IndexOf('/', StringComparison.Ordinal) + 1)], StringComparison.OrdinalIgnoreCase)));
        return name is null ? null : Path.Combine(CopiesOf(status.Recipe, status.Game!)?.FolderOf(1) ?? status.Game!.Folder, name);
    }

    /// <returns>Uma tarefa que termina quando todas as cópias fecharem.</returns>
    public async Task<Task<PlayResult>> PlayCopiesAsync(GameStatus status, Func<IReadOnlyList<PadState>> readPads, int players, ScreenArea screen)
    {
        var devices = InstanceArguments.AssignDevices(readPads(), players);
        var copies = await PrepareCopiesAsync(status, devices, screen).ConfigureAwait(true);
        await GuardSavesAsync(status).ConfigureAwait(true);
        Log.Write($"{status.Recipe.Id}: abrindo {copies.Count} cópias ({string.Join(", ", devices.Select(d => d.Slot is { } slot ? $"controle {slot + 1}" : "teclado"))})");
        var started = DateTime.UtcNow;
        Task closed;
        CopiesOpen = true;
        try
        {
            closed = await _options.StartCopies(copies, readPads).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CopiesOpen = false;
            Log.Write($"{status.Recipe.Id}: não abriu ({ex.Message})");
            // As cópias já foram encerradas: a partida termina aqui.
            ReturnSaves(status.Recipe, status.Game!);
            throw;
        }

        return FinishAsync(status, WaitCopiesAsync(), started);

        async Task<PlayEnd> WaitCopiesAsync()
        {
            try
            {
                await closed.ConfigureAwait(false);
            }
            finally
            {
                CopiesOpen = false;
            }

            return PlayEnd.Closed;
        }
    }

    /// <param name="users">Outro lugar para os saves e a configuração das cópias. Só o teste automático usa.</param>
    private async Task<IReadOnlyList<GameCopy>> PrepareCopiesAsync(GameStatus status, IReadOnlyList<PlayerDevice> devices, ScreenArea screen, string? users = null)
    {
        if (IsRunning(status.Recipe, status.Game!)) throw new LaunchException(LaunchFailure.AlreadyOpen);
        if (!status.Game!.FullyInstalled) throw new GameNotReadyException();
        EnsureSteamIsOpen();
        var layout = Settings.Layouts.GetValueOrDefault(status.Recipe.Id);
        if (CopiesOf(status.Recipe, status.Game, users) is not { } own)
            return InstanceLauncher.Prepare(status.Recipe, new GameFolder(status.Game.Folder), status.Installed!, devices, screen, Settings.PhotonAppId, layout);
        if (!await Task.Run(() => own.IsCurrent).ConfigureAwait(true))
        {
            Log.Write($"{status.Recipe.Id}: pastas dos jogadores desatualizadas, montando de novo");
            await InstallAsync(status, new Progress<InstallProgress>(), CancellationToken.None).ConfigureAwait(true);
        }

        return InstanceLauncher.Prepare(status.Recipe, own, devices, screen, layout);
    }

    private bool IsSteamOpen() => SteamFolder is not null && _options.Environment.IsRunning(Path.Combine(SteamFolder, "steam.exe"));

    /// <summary>As cópias abrem direto pelo executável, e sem a Steam aberta elas fecham sozinhas.</summary>
    private void EnsureSteamIsOpen()
    {
        var steam = SteamFolder is null ? null : Path.Combine(SteamFolder, "steam.exe");
        if (!File.Exists(steam)) throw new LaunchException(LaunchFailure.SteamNotFound);
        var open = IsSteamOpen();
        if (open && _options.Environment.IsSteamSignedIn) return;
        // Já aberta, isto só traz a janela dela para a frente.
        _options.Start(new ProcessStartInfo(steam) { UseShellExecute = false });
        throw new LaunchException(open ? LaunchFailure.SteamSignedOut : LaunchFailure.SteamStarting);
    }

    /// <summary>Texto para colar numa mensagem. Só é montado quando a pessoa pede.</summary>
    public string BuildDiagnostics(int connectedPads)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"SofaCoop {Version}");
        text.AppendLine(CultureInfo.InvariantCulture, $"{RuntimeInformation.OSDescription}, {RuntimeInformation.OSArchitecture}, .NET {Environment.Version}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Memória: {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024 / 1024} MB; controles: {connectedPads}; Steam: {(SteamFolder is null ? "não encontrada" : "encontrada")}");
        var joyCons = JoyCons.Status;
        text.AppendLine(CultureInfo.InvariantCulture, $"Joy-Con: componente {(joyCons.Ready ? "instalado" : "ausente")}; Bluetooth {(joyCons.Bluetooth ? "ligado" : "desligado")}; jogadores {joyCons.Players.Count}; esperando {joyCons.Waiting.Count}");
        foreach (var recipe in Recipes)
        {
            text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"[{recipe.Id}] {recipe.Status}");
            try
            {
                var status = GetStatus(recipe);
                if (status.Game is not { } game)
                {
                    text.AppendLine("jogo não encontrado");
                    continue;
                }

                text.AppendLine(CultureInfo.InvariantCulture, $"pasta {game.Folder}; build {game.Build ?? "?"}; completo {game.FullyInstalled}; compatibilidade {status.Build}");
                if (status.Installed is not { } record) continue;
                text.AppendLine(CultureInfo.InvariantCulture, $"instalado em {record.InstalledAt:u}, build {record.GameBuild ?? "?"}, {record.Files.Count} arquivos");
                if (recipe.Launch.SelfTest is not null) text.AppendLine(CultureInfo.InvariantCulture, $"teste automático: {FindSelfTest(status)?.ToString() ?? "não rodou"}");
                var own = CopiesOf(recipe, game);
                foreach (var file in own is null ? InstallerFor(game).FindChanges() : []) text.AppendLine(CultureInfo.InvariantCulture, $"  mudou: {file}");
                var logs = Path.Combine(game.Folder, "BepInEx");
                foreach (var place in own is null ? [game.Folder] : Enumerable.Range(1, recipe.Players.Max).Select(own.FolderOf))
                    foreach (var log in ModLogs) AppendTail(text, Path.Combine(place, log));
                // Com várias cópias, cada jogador tem o próprio registro.
                if (Directory.Exists(logs))
                    foreach (var log in Directory.EnumerateFiles(logs, "SplitScreen_P?.log").Order(StringComparer.Ordinal)) AppendTail(text, log);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InstallException)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"falha ao ler: {ex.Message}");
            }
        }

        AppendTail(text, Log.FilePath);
        // O registro do mod é lido inteiro, e ele recebe o código da Photon.
        if (Settings.PhotonAppId is { } appId) text.Replace(appId, "<código da Photon>");
        return Redactor.ForCurrentUser().Clean(text.ToString());
    }

    private static void AppendTail(StringBuilder text, string path)
    {
        if (!File.Exists(path)) return;
        text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"--- {Path.GetFileName(path)}");
        var tail = new Queue<string>();
        var problems = 0;
        foreach (var line in ReadShared(path))
        {
            tail.Enqueue(line);
            if (tail.Count <= LogTailLines) continue;
            // A falha do mod acontece ao abrir: numa partida longa, ela ficaria fora do final.
            if (tail.Dequeue() is var old && ModLog.IsProblem(old) && problems++ < MaxProblemLines) text.AppendLine(old);
        }

        foreach (var line in tail) text.AppendLine(line);
    }

    /// <summary>O jogo aberto mantém o registro dele aberto para escrita.</summary>
    private static IEnumerable<string> ReadShared(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        while (reader.ReadLine() is { } line) yield return line;
    }

    private string DownloadOf(RecipePackage package) => Path.Combine(_options.DataFolder, "downloads", package.Sha256 + ".zip");

    /// <summary>O primeiro pacote que só a pessoa pode baixar e que ainda não está aqui.</summary>
    /// <remarks>Procura também na pasta de downloads dela, pelo conteúdo: o nome do arquivo não importa.</remarks>
    public RecipePackage? FindManual(Recipe recipe) => recipe.Packages.FirstOrDefault(package =>
        PackageReference.TryParse(package.Source, package.Ref, out var reference) && reference.DownloadUri is null && !IsHere(package));

    /// <summary>A pessoa baixou o mod certo, mas não a versão conferida. O Nexus põe o número do mod no nome do arquivo.</summary>
    public bool HasOtherVersion(RecipePackage package)
    {
        if (_options.DownloadsFolder() is not { } folder || !Directory.Exists(folder)) return false;
        return Directory.EnumerateFiles(folder, $"*-{package.Ref.Split('/')[1]}-*").Any(f => Path.GetExtension(f).ToUpperInvariant() is ".ZIP" or ".7Z" or ".RAR");
    }

    private bool IsHere(RecipePackage package)
    {
        var file = DownloadOf(package);
        if (FileHash.ComputeIfExists(file) == package.Sha256) return true;
        if (_options.DownloadsFolder() is not { } folder || !Directory.Exists(folder)) return false;
        try
        {
            foreach (var found in new DirectoryInfo(folder).EnumerateFiles().Where(f => f.Length == package.SizeBytes))
            {
                if (FileHash.Compute(found.FullName) != package.Sha256) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                found.CopyTo(file, overwrite: true);
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // O navegador ainda está gravando. Quem chamou tenta de novo.
        }

        return false;
    }

    private async Task<string> FetchAsync(RecipePackage package, IProgress<double> progress, CancellationToken cancellation)
    {
        var file = DownloadOf(package);
        if (!PackageReference.TryParse(package.Source, package.Ref, out var reference)) throw new InvalidOperationException($"{package.Id}: referência inválida");
        // Conferido de novo ao abrir.
        if (reference.DownloadUri is null) return await Task.Run(() => IsHere(package), cancellation).ConfigureAwait(false) ? file : throw new ManualDownloadException(package);
        await FetchAsync(reference.DownloadUri, file, package.Sha256, package.SizeBytes, progress, cancellation).ConfigureAwait(false);
        return file;
    }

    private async Task FetchAsync(Uri address, string file, string sha256, long bytes, IProgress<double> progress, CancellationToken cancellation)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (await Task.Run(() => FileHash.ComputeIfExists(file), cancellation).ConfigureAwait(false) == sha256) return;
        await _options.Downloader.DownloadAsync(address, file, sha256, bytes, progress, cancellation).ConfigureAwait(false);
    }

    /// <param name="recipe">Obrigatória para mexer em saves: com uma pasta por pessoa, eles ficam em outro lugar.</param>
    private Installer InstallerFor(InstalledGame game, Recipe? recipe = null) =>
        new(Path.Combine(_options.DataFolder, "state"), new GameFolder(game.Folder), environment: recipe is null ? _options.Environment : GameCopies.EnvironmentFor(recipe, UsersFolder, _options.Environment));

    /// <summary>Repassa na hora. <see cref="Progress{T}"/> criaria uma fila para cada etapa interna.</summary>
    private sealed class Relay(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}

public enum InstallStage
{
    Downloading,
    Installing,
}

public readonly record struct InstallProgress(InstallStage Stage, double Fraction);
