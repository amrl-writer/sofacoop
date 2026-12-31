using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SofaCoop.Core;
using SofaCoop.Core.Install;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Platform.Install;

/// <summary>
/// Uma pasta de jogo por pessoa, com o mod dentro (ADR 0019). A pasta da Steam só é lida. Os arquivos grandes são links
/// físicos: aparecem nas duas pastas e ocupam o disco uma vez só. As pastas são descartáveis; os saves ficam em outro lugar.
/// </summary>
public sealed partial class GameCopies
{
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(15);
    private const string MarkerName = "sofacoop.json";
    private const long LinkFromBytes = 1024 * 1024;
    private const long SpaceMarginBytes = 64L * 1024 * 1024;

    private readonly Recipe _recipe;
    private readonly GameFolder _game;
    private readonly string? _build;
    private readonly InstallEnvironment _environment;

    /// <param name="usersFolder">Onde ficam os saves e a configuração de cada jogador, de todos os jogos.</param>
    public GameCopies(Recipe recipe, InstalledGame game, string usersFolder, InstallEnvironment environment)
    {
        (_recipe, _build, _environment) = (recipe, game.Build, environment);
        _game = new GameFolder(game.Folder);
        // No mesmo disco do jogo, que é onde link físico funciona.
        Root = Path.Combine(Path.GetDirectoryName(_game.Root)!, "SofaCoop", recipe.Id);
        // O jogo abre em outra pasta: um caminho relativo apontaria para outro lugar, e ele ignoraria a configuração.
        Users = Path.GetFullPath(Path.Combine(usersFolder, recipe.Id));
    }

    public string Root { get; }

    private string Users { get; }

    private string MarkerPath => Path.Combine(Root, MarkerName);

    /// <param name="Source">Nome, tamanho e data de tudo que havia no jogo.</param>
    /// <param name="Program">A versão do SofaCoop e da receita que montou.</param>
    private sealed record Marker(InstallRecord Record, string Source, string Program);

    public InstallRecord? Installed => ReadMarker()?.Record;

    private string Program => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
        $"{typeof(GameCopies).Module.ModuleVersionId}|{string.Join('|', _recipe.Packages.SelectMany(p => p.Install.Select(i => $"{p.Sha256} {i}")))}")));

    /// <summary>De 1 em diante.</summary>
    public string FolderOf(int player) => Path.Combine(Root, player.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public string UserOf(int player) => Path.Combine(Users, player.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public bool IsRunning => Enumerable.Range(1, _recipe.Players.Max).Any(p => _environment.IsRunning(Path.Combine(FolderOf(p), _recipe.Game.Executable.Value)));

    /// <summary>Falso quando a Steam atualizou o jogo, o SofaCoop mudou ou falta algum arquivo do mod: é só montar de novo.</summary>
    public bool IsCurrent
    {
        get
        {
            if (ReadMarker() is not { } marker || marker.Program != Program || marker.Source != DescribeSource()) return false;
            return Enumerable.Range(1, _recipe.Players.Max).All(player =>
            {
                if (!Directory.Exists(FolderOf(player))) return false;
                var folder = new GameFolder(FolderOf(player));
                // Configuração muda de propósito. O que roda, não.
                return folder.FileExists(_recipe.Game.Executable) && marker.Record.Files.All(f => FileHash.ComputeIfExists(folder.Resolve(SafeRelativePath.Parse(f.Path))) is { } hash && (hash == f.NewSha256 || !IsCode(f.Path)));
            });
        }
    }

    /// <summary>
    /// O jogo da Steam não é mais o de quando as pastas foram montadas. Logo depois de uma partida, ou a Steam atualizou,
    /// ou o jogo escreveu num arquivo grande, que é o mesmo nas duas pastas.
    /// </summary>
    public bool OriginalChanged => ReadMarker() is { } marker && marker.Source != DescribeSource();

    /// <summary>Os saves de cada jogador, como <see cref="EnvironmentFor"/> os enxerga.</summary>
    public static IReadOnlyList<BackupPathOperation> SavesOf(Recipe recipe, IReadOnlyList<BackupPathOperation> saves) => recipe.Launch.Copies is null ? saves :
        [.. Enumerable.Range(1, recipe.Players.Max).SelectMany(player => saves.Select(s => UserRoot(s.Root) is { } root ? s with { Path = SafeRelativePath.Parse($"{player}/{root}").Append(s.Path.Value) } : s))];

    /// <summary>As pastas do Windows que os jogos daqui enxergam são as de cada jogador.</summary>
    public static InstallEnvironment EnvironmentFor(Recipe recipe, string usersFolder, InstallEnvironment real) =>
        recipe.Launch.Copies is null ? real : new CopyEnvironment(real, Path.Combine(usersFolder, recipe.Id));

    /// <summary>Monta do zero, ao lado, e só então troca. Uma queda no meio não deixa pasta pela metade com cara de pronta.</summary>
    public void Build(IReadOnlyDictionary<string, IPackageContents> packages, IProgress<double>? progress = null)
    {
        if (IsRunning) throw new InstallException(InstallFailure.GameRunning);
        using var _ = Lock();
        var building = Root + ".montando";
        try
        {
            Discard(building);
            var needed = SpaceMarginBytes + (_recipe.Players.Max * Files(_game.Root).Where(f => !Links(f)).Sum(f => f.Length));
            Directory.CreateDirectory(building);
            if (_environment.FreeBytes(building) < needed) throw new InstallException(InstallFailure.NotEnoughSpace, needed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var source = DescribeSource();
            IReadOnlyList<FileRecord> files = [];
            for (var player = 1; player <= _recipe.Players.Max; player++)
            {
                var folder = Path.Combine(building, Path.GetFileName(FolderOf(player)));
                Mirror(folder);
                files = Install(new GameFolder(folder), packages);
                progress?.Report((double)player / _recipe.Players.Max);
            }

            var record = new InstallRecord(InstallRecord.CurrentVersion, _recipe.Id, Root, _build, _environment.Now, files, [], []);
            File.WriteAllText(Path.Combine(building, MarkerName), JsonSerializer.Serialize(new Marker(record, source, Program)));
            Discard(Root);
            Directory.Move(building, Root);
            // O antivírus costuma agir logo depois da gravação.
            if (!IsCurrent) throw new InstallException(InstallFailure.FileBlocked);
        }
        catch (Exception ex) when (Installer.Translate(ex) is { } failure)
        {
            TryDiscard(building);
            throw failure;
        }
        catch
        {
            TryDiscard(building);
            throw;
        }
    }

    /// <summary>Apaga as pastas montadas. Os saves de coop ficam.</summary>
    public void Remove()
    {
        if (IsRunning) throw new InstallException(InstallFailure.GameRunning);
        try
        {
            using (Lock())
            {
                DeleteRests();
                Discard(Root);
            }

            if (Path.GetDirectoryName(Root) is { } parent && Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent);
        }
        catch (Exception ex) when (Installer.Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>Sobra de uma montagem ou remoção interrompida.</summary>
    public void CleanUp()
    {
        if (!Directory.Exists(Path.GetDirectoryName(Root))) return;
        using var _ = Lock();
        DeleteRests();
    }

    /// <summary>Duas janelas do launcher não podem montar e limpar ao mesmo tempo.</summary>
    private FileStream Lock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Root)!);
        try
        {
            return new FileStream(Root + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException ex)
        {
            throw new InstallException(InstallFailure.Busy, inner: ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InstallException(InstallFailure.NoPermission, ex.Message, ex);
        }
    }

    private void DeleteRests()
    {
        foreach (var rest in new[] { Root + ".montando", Root + ".saindo" }) DeleteTree(rest);
    }

    /// <summary>Escreve a configuração desta partida e diz como abrir a cópia de um jogador.</summary>
    public ProcessStartInfo Prepare(InstanceContext context)
    {
        var setup = _recipe.Launch.Copies!;
        var folder = new GameFolder(FolderOf(context.Player));
        var user = UserOf(context.Player);
        foreach (var name in new[] { "AppData/Roaming", "AppData/Local", "AppData/LocalLow", "Documents" }) Directory.CreateDirectory(Path.Combine(user, name));
        var home = new GameFolder(user);

        foreach (var file in setup.Ini.GroupBy(i => i.File))
        {
            var current = folder.FileExists(file.Key) ? folder.ReadAllBytes(file.Key) : [];
            var text = file.Aggregate(ConfigEditor.Decode(current), (text, i) => ConfigEditor.SetIni(text, i.Section, i.Key, InstanceArguments.ExpandText(i.Value, context)));
            Write(folder.Resolve(file.Key), ConfigEditor.Encode(text, current));
        }

        foreach (var file in setup.Files)
        {
            var text = string.Join("\r\n", file.Lines.Select(l => InstanceArguments.ExpandText(l, context))) + "\r\n";
            Encoding encoding = file.Utf16 ? new UnicodeEncoding(false, true) : new UTF8Encoding(false);
            Write(home.Resolve(SafeRelativePath.Parse(UserRoot(file.Root)!).Append(file.Path.Value)), [.. encoding.GetPreamble(), .. encoding.GetBytes(text)]);
        }

        var executable = folder.Resolve(setup.Launcher ?? _recipe.Game.Executable);
        var start = new ProcessStartInfo(executable, InstanceArguments.Expand(_recipe.Launch.Arguments, context)) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(executable)! };
        // O Windows monta o endereço das pastas da pessoa a partir destas variáveis.
        start.Environment["USERPROFILE"] = user;
        start.Environment["APPDATA"] = Path.Combine(user, "AppData", "Roaming");
        start.Environment["LOCALAPPDATA"] = Path.Combine(user, "AppData", "Local");
        return start;
    }

    private static string? UserRoot(BackupRoot root) => root switch
    {
        BackupRoot.RoamingAppData => "AppData/Roaming",
        BackupRoot.LocalAppData => "AppData/Local",
        BackupRoot.LocalLowAppData => "AppData/LocalLow",
        _ => null,
    };

    private static bool IsCode(string path) => Path.GetExtension(path).ToUpperInvariant() is ".EXE" or ".DLL";

    private Marker? ReadMarker()
    {
        try
        {
            return File.Exists(MarkerPath) ? JsonSerializer.Deserialize<Marker>(File.ReadAllText(MarkerPath)) : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Sem conseguir ler, monta de novo.
            return null;
        }
    }

    private string DescribeSource()
    {
        var text = string.Join('\n', Files(_game.Root).Select(f => $"{Path.GetRelativePath(_game.Root, f.FullName)}|{f.Length}|{f.LastWriteTimeUtc.Ticks}").Order(StringComparer.OrdinalIgnoreCase));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static IEnumerable<FileInfo> Files(string folder)
    {
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
        {
            if (GameFolder.IsLink(entry.FullName)) throw new UnsafeLinkException(entry.FullName);
            // A listagem da pasta não mostra na hora o que foi escrito por outro link do mesmo arquivo: pergunta a cada um.
            if (entry is FileInfo file) yield return new FileInfo(file.FullName);
            else
                foreach (var inside in Files(entry.FullName)) yield return inside;
        }
    }

    /// <summary>
    /// Arquivo pequeno é copiado: é onde ficam configuração e registro, e escrever num link mudaria o original.
    /// Só leitura também, porque apagar o link exigiria tirar essa marca do original.
    /// </summary>
    private static bool Links(FileInfo file) => file.Length >= LinkFromBytes && !file.IsReadOnly;

    private void Mirror(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var file in Files(_game.Root))
        {
            var target = Path.Combine(folder, Path.GetRelativePath(_game.Root, file.FullName));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (Links(file))
            {
                if (!CreateHardLink(target, file.FullName, 0)) throw LinkError(new Win32Exception());
                continue;
            }

            file.CopyTo(target);
            File.SetAttributes(target, FileAttributes.Normal);
        }
    }

    /// <summary>1, 17 e 50: o disco não sabe fazer link, ou a pasta está em outro disco.</summary>
    private static Exception LinkError(Win32Exception error) => error.NativeErrorCode switch
    {
        1 or 17 or 50 => new InstallException(InstallFailure.NoHardLinks, error.Message),
        5 => new UnauthorizedAccessException(error.Message),
        _ => new IOException(error.Message),
    };

    private List<FileRecord> Install(GameFolder folder, IReadOnlyDictionary<string, IPackageContents> packages)
    {
        var files = new List<FileRecord>();
        foreach (var file in InstallPlanner.Create(_recipe, packages, folder).Files)
        {
            var target = folder.Resolve(file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // Apagar antes solta o link. Gravar por cima mudaria o jogo da pessoa.
            File.Delete(target);
            using (var content = Installer.OpenOrigin(file.Origin, packages))
            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
                content.CopyTo(output);
            files.Add(new FileRecord(file.Path.Value, FileHash.Compute(target), null, null));
        }

        return files;
    }

    private static void Write(string path, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path + Installer.TemporarySuffix, content);
        File.Move(path + Installer.TemporarySuffix, path, overwrite: true);
    }

    /// <summary>Perde o nome antes de ser apagada: pasta pela metade não pode parecer pronta.</summary>
    private void Discard(string folder)
    {
        if (!Directory.Exists(folder)) return;
        var leaving = folder.EndsWith(".montando", StringComparison.Ordinal) ? folder : folder + ".saindo";
        if (leaving != folder)
        {
            DeleteTree(leaving);
            MoveWhenFree(folder, leaving);
        }

        DeleteTree(leaving);
    }

    /// <summary>Logo depois de fechar, o Windows ainda segura os arquivos do jogo por alguns instantes.</summary>
    private static void MoveWhenFree(string from, string to)
    {
        for (var limit = Stopwatch.StartNew(); ;)
        {
            try
            {
                Directory.Move(from, to);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && limit.Elapsed < ReleaseTimeout)
            {
                Thread.Sleep(250);
            }
        }
    }

    private void TryDiscard(string folder)
    {
        try
        {
            Discard(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A próxima montagem ou a próxima abertura limpa.
        }
    }

    /// <summary>Não entra em atalho de pasta, e apagar um link físico não apaga o original.</summary>
    private void DeleteTree(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        {
            if (!File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly)) continue;
            // A marca é do arquivo, não do link: tirar aqui tira do original, que recebe de volta.
            var inGame = Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar, 2);
            var original = inGame.Length == 2 ? Path.Combine(_game.Root, inGame[1]) : file;
            var marked = original != file && File.Exists(original) && File.GetAttributes(original).HasFlag(FileAttributes.ReadOnly);
            File.SetAttributes(file, FileAttributes.Normal);
            try
            {
                File.Delete(file);
            }
            finally
            {
                if (marked) File.SetAttributes(original, File.GetAttributes(original) | FileAttributes.ReadOnly);
            }
        }

        Directory.Delete(folder, recursive: true);
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateHardLink(string link, string existing, nint security);

    private sealed class CopyEnvironment(InstallEnvironment real, string users) : InstallEnvironment
    {
        public override long FreeBytes(string folder) => real.FreeBytes(folder);
        public override bool IsRunning(string executablePath) => real.IsRunning(executablePath);
        public override bool IsSteamSignedIn => real.IsSteamSignedIn;
        public override TimeSpan CloseGrace => real.CloseGrace;
        public override DateTimeOffset Now => real.Now;
        public override IReadOnlyList<string> BackupRootFolders(BackupRoot root) => UserRoot(root) is null ? real.BackupRootFolders(root) : [users];
    }
}
