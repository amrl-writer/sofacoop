using System.IO.Compression;
using System.Text;
using System.Text.Json;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Install;

namespace SofaCoop.Integration.Tests;

/// <summary>Jogo falso numa pasta temporária, com um mod que cria, sobrescreve e configura arquivos.</summary>
internal sealed class Sandbox : IDisposable
{
    private readonly string _base = Path.Combine(Path.GetTempPath(), "sofacoop-testes", Guid.NewGuid().ToString("N"));
    private readonly List<IDisposable> _open = [];

    public Sandbox()
    {
        Directory.CreateDirectory(GamePath);
        Put("Jogo.exe", "executavel");
        Put("dados/base.pak", "dados do jogo");
        Put("dados/config.ini", "; do jogo\n[Video]\nLargura = 1920\n");
        Put("winhttp.dll", "biblioteca original");
        File.SetAttributes(At("winhttp.dll"), FileAttributes.ReadOnly);
        Directory.CreateDirectory(At("vazia"));
        Put(Path.Combine(UserPath, "Estudio", "save.dat"), "progresso");
        Directory.CreateDirectory(StatePath);
    }

    public string GamePath => Path.Combine(_base, "jogo");
    public string StatePath => Path.Combine(_base, "estado");
    public string UserPath => Path.Combine(_base, "usuario");
    public FakeEnvironment Environment { get; } = new();

    public string At(string relative) => Path.Combine(GamePath, relative);

    public void Put(string relative, string text)
    {
        var path = At(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public string Zip(params (string Name, string Text)[] files) => ZipWith(archive =>
    {
        foreach (var (name, text) in files)
        {
            using var stream = archive.CreateEntry(name).Open();
            stream.Write(Encoding.UTF8.GetBytes(text));
        }
    });

    public string ZipWith(Action<ZipArchive> build)
    {
        var path = Path.Combine(_base, Guid.NewGuid().ToString("N") + ".zip");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        build(archive);
        return path;
    }

    public ZipPackage OpenZip(string path)
    {
        var package = ZipPackage.Open(path, FileHash.Compute(path), ArchiveLimits.Default);
        _open.Add(package);
        return package;
    }

    public IPackageContents OpenAny(string path)
    {
        var package = ZipPackage.OpenAny(path, FileHash.Compute(path), ArchiveLimits.Default);
        _open.Add((IDisposable)package);
        return package;
    }

    public Installer Installer(IDisk? disk = null)
    {
        Environment.UserFolder = UserPath;
        return new Installer(StatePath, new GameFolder(GamePath), disk, Environment);
    }

    public (InstallPlan Plan, Dictionary<string, IPackageContents> Packages) StandardMod()
    {
        var package = OpenZip(Zip(
            ("Pacote/winhttp.dll", "do mod"),
            ("Pacote/BepInEx/core/a.dll", "aaa"),
            ("Pacote/BepInEx/plugins/mod/b.dll", "bbb"),
            ("LEIAME.md", "não instala")));
        return Plan(package, """
            {"op":"extract","from":"Pacote","to":"."},
            {"op":"writeIni","file":"dados/config.ini","section":"Coop","key":"Jogadores","value":"2"},
            {"op":"backupPath","root":"localLowAppData","path":"Estudio"}
            """);
    }

    public (InstallPlan Plan, Dictionary<string, IPackageContents> Packages) Plan(IPackageContents package, string operations)
    {
        var packages = new Dictionary<string, IPackageContents> { ["mod"] = package };
        return (InstallPlanner.Create(Read(operations), packages, new GameFolder(GamePath)), packages);
    }

    private static Recipe Read(string operations) => RecipeReader.Read(Encoding.UTF8.GetBytes($$"""
            {
              "schemaVersion": 1, "id": "jogo-falso",
              "game": { "name": "Jogo Falso", "steamAppId": 999, "executable": "Jogo.exe" },
              "mode": "native-splitscreen", "players": { "min": 2, "max": 4 },
              "testedGameBuilds": [], "status": "experimental", "launch": { "kind": "steam" },
              "packages": [{
                "id": "mod", "source": "github", "ref": "a/b/v1/c.zip", "author": "Autor",
                "sha256": "{{new string('a', 64)}}", "sizeBytes": 1, "install": [{{operations}}]
              }]
            }
            """));

    /// <summary>Só a receita, para quando o plano é recusado de propósito na pasta do jogo.</summary>
    public (Recipe Recipe, Dictionary<string, IPackageContents> Packages) Mod(IPackageContents package, string operations) => (Read(operations), new() { ["mod"] = package });

    /// <summary>Tudo que existe na pasta do jogo: pastas, conteúdo e atributo de somente leitura.</summary>
    public string Snapshot() => JsonSerializer.Serialize(Directory
        .EnumerateFileSystemEntries(GamePath, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .Select(p => Directory.Exists(p)
            ? Path.GetRelativePath(GamePath, p) + "/"
            : $"{Path.GetRelativePath(GamePath, p)}={FileHash.Compute(p)} ro={File.GetAttributes(p).HasFlag(FileAttributes.ReadOnly)} {File.GetLastWriteTimeUtc(p).Ticks}"));

    public void Dispose()
    {
        foreach (var item in _open) item.Dispose();
        foreach (var file in Directory.EnumerateFiles(_base, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            File.SetAttributes(file, FileAttributes.Normal);
        // O antivírus pode segurar por um instante um executável que acabou de fechar.
        var limit = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                Directory.Delete(_base, recursive: true);
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && limit.Elapsed < TimeSpan.FromSeconds(10))
            {
                Thread.Sleep(50);
            }
        }
    }
}

internal sealed class FakeEnvironment : InstallEnvironment
{
    public string UserFolder { get; set; } = "";
    public bool Running { get; set; }

    /// <summary>Nome do único programa aberto, quando o teste precisa separar um do outro.</summary>
    public string? OnlyRunning { get; set; }
    public bool SteamSignedIn { get; set; } = true;
    public override bool IsSteamSignedIn => SteamSignedIn;

    public long Free { get; set; } = long.MaxValue;

    public override long FreeBytes(string folder) => Free;

    public override bool IsRunning(string executablePath) => (ClosesAfter is > 0 && ClosesAfter-- > 0) || Running || (OnlyRunning is not null && Path.GetFileName(executablePath) == OnlyRunning);

    public override TimeSpan CloseGrace => ClosesAfter is null ? TimeSpan.Zero : TimeSpan.FromSeconds(3);

    /// <summary>Quantas perguntas até o programa aparecer fechado.</summary>
    public int? ClosesAfter { get; set; }

    public IReadOnlyList<string>? CloudFolders { get; set; }

    public override IReadOnlyList<string> BackupRootFolders(BackupRoot root) => root == BackupRoot.SteamCloud ? CloudFolders ?? [] : [UserFolder];
}

/// <summary>
/// Falha na operação número <paramref name="failAt"/>, depois de gravar só metade quando é escrita.
/// Com <paramref name="powerLoss"/>, nada mais funciona dali em diante, nem o desfazer.
/// </summary>
internal sealed class FaultyDisk(int failAt, bool powerLoss) : IDisk
{
    private readonly WindowsDisk _real = new();
    private int _count;

    public bool Failed { get; private set; }

    public void CreateDirectory(string path) => Run(() => _real.CreateDirectory(path));

    public void Write(string path, Stream content) => Run(() => _real.Write(path, content), () => File.WriteAllText(path, "metade"));

    public void Copy(string source, string destination) => Run(() => _real.Copy(source, destination), () => File.WriteAllText(destination, "metade"));

    public void MoveReplace(string source, string destination) => Run(() => _real.MoveReplace(source, destination));

    public void MoveNew(string source, string destination) => Run(() => _real.MoveNew(source, destination));

    public void MoveDirectory(string source, string destination) => Run(() => _real.MoveDirectory(source, destination));

    public void DeleteFile(string path) => Run(() => _real.DeleteFile(path));

    public void DeleteEmptyDirectory(string path) => Run(() => _real.DeleteEmptyDirectory(path));

    private void Run(Action action, Action? half = null)
    {
        _count++;
        if (_count == failAt)
        {
            Failed = true;
            half?.Invoke();
            throw new IOException("falha simulada");
        }

        if (Failed && powerLoss) throw new IOException("sem energia");
        action();
    }
}
