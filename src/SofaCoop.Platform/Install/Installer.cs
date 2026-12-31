using System.Diagnostics;
using System.Globalization;
using SofaCoop.Core;
using SofaCoop.Core.Install;
using SofaCoop.Core.Packages;
using SofaCoop.Core.Planning;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Install;

public enum RestoreMode
{
    /// <summary>Arquivo alterado depois da instalação fica onde está.</summary>
    KeepChanged,

    /// <summary>Arquivo alterado ou criado pelo mod vai para uma pasta do launcher, e o jogo volta ao original.</summary>
    SetAsideChanged,
}

/// <param name="Kept">Arquivos que continuam na pasta do jogo porque mudaram depois da instalação.</param>
/// <param name="SetAside">Arquivos guardados na pasta do launcher.</param>
/// <param name="SetAsideFolder">Onde estão os guardados.</param>
public sealed record RestoreReport(IReadOnlyList<string> Kept, IReadOnlyList<string> SetAside, string SetAsideFolder);

public enum RecoveryResult
{
    NothingToDo,
    InstallUndone,
    InstallConfirmed,
    UninstallFinished,
}

/// <summary>Instala, desfaz e recupera. Nada aqui apaga arquivo que o launcher não gravou.</summary>
public sealed class Installer
{
    public const string TemporarySuffix = ".sofacoop-tmp";
    private const long SpaceMarginBytes = 64L * 1024 * 1024;

    private readonly GameFolder _game;
    private readonly StateStore _state;
    private readonly IDisk _disk;
    private readonly InstallEnvironment _environment;
    private readonly TimeProvider _time;
    private readonly SaveKeeper _saves;

    public Installer(string stateRoot, GameFolder game, IDisk? disk = null, InstallEnvironment? environment = null, TimeProvider? time = null)
    {
        _game = game;
        _disk = disk ?? new WindowsDisk();
        _state = new StateStore(stateRoot, game.Root, _disk);
        _environment = environment ?? new InstallEnvironment();
        _time = time ?? TimeProvider.System;
        _saves = new SaveKeeper(_state, _game, _disk, _environment, _time);
    }

    private string ProbePath => Path.Combine(_game.Root, "sofacoop-teste" + TemporarySuffix);

    public InstallRecord? Installed => _state.ReadInstalled();

    public bool NeedsRecovery => _state.ReadPending() is not null;

    public void Install(InstallPlan plan, IReadOnlyDictionary<string, IPackageContents> packages, string? gameBuild, IProgress<double>? progress = null)
    {
        using var _ = _state.Lock();
        if (NeedsRecovery) throw new InstallException(InstallFailure.RecoveryNeeded);
        if (Installed is not null) throw new InstallException(InstallFailure.AlreadyInstalled);

        InstallRecord? record = null;
        try
        {
            CheckEnvironment(plan);
            // Sobra de uma tentativa que caiu antes do diário: a pasta do jogo não foi tocada.
            _state.ClearFolder(_state.StagingFolder);
            _state.ClearFolder(_state.BackupFolder);

            record = Prepare(plan, packages, gameBuild, progress);
            _state.WritePending(new PendingOperation(PendingKind.Install, RestoreMode.SetAsideChanged, record));
            Apply(record, progress);
            _state.WriteInstalled(record);
            _state.DeletePending();
            _state.ClearFolder(_state.StagingFolder);
        }
        catch (Exception ex)
        {
            // Já confirmada: só faltou limpar temporários, o que a próxima abertura resolve.
            if (record is not null && Installed is not null) return;
            var failure = Translate(ex);
            try
            {
                if (File.Exists(ProbePath)) _disk.DeleteFile(ProbePath);
                if (NeedsRecovery) Undo(record!, RestoreMode.SetAsideChanged);
                _state.DeletePending();
                _state.ClearFolder(_state.StagingFolder);
                _state.ClearFolder(_state.BackupFolder);
            }
            catch (Exception undo) when (undo is IOException or UnauthorizedAccessException or UnsafeLinkException)
            {
                throw new InstallException(InstallFailure.RollbackPending, undo.Message, ex);
            }

            if (failure is null) throw;
            throw failure;
        }
    }

    /// <summary>Uma partida ou uma troca de save não terminou, por exemplo porque o launcher fechou antes.</summary>
    public bool HasOpenSession => _state.ReadSession() is not null || _state.ReadRestore() is not null;

    public bool HasSaveCopies => _saves.HasCopies;

    /// <summary>Chamar antes de abrir o jogo. Se não der para guardar os saves, falha, e o jogo não deve abrir.</summary>
    /// <returns>Quantos saves apagados numa partida anterior voltaram agora.</returns>
    public int BeginSession(IReadOnlyList<BackupPathOperation> saves)
    {
        using var _ = _state.Lock();
        try
        {
            _saves.FinishRestore(saves);
            var returned = _saves.End(saves);
            _saves.Begin(saves);
            return returned;
        }
        catch (Exception ex) when (Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>Chamar com o jogo já fechado.</summary>
    /// <returns>Quantos saves apagados durante a partida voltaram.</returns>
    public int EndSession(IReadOnlyList<BackupPathOperation> saves, bool everything = false)
    {
        using var _ = _state.Lock();
        try
        {
            _saves.FinishRestore(saves);
            return _saves.End(saves, everything);
        }
        catch (Exception ex) when (Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    public IReadOnlyList<SaveCopy> ListSaves(IReadOnlyList<BackupPathOperation> saves)
    {
        try
        {
            return _saves.List(saves);
        }
        catch (Exception ex) when (Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>Troca o save de agora pelo de uma cópia. O de agora fica guardado antes.</summary>
    public void RestoreSave(IReadOnlyList<BackupPathOperation> saves, string id)
    {
        using var _ = _state.Lock();
        try
        {
            if (StaysOpen(() => Directory.GetFiles(_game.Root, "*.exe").Any(_environment.IsRunning), _environment.CloseGrace)) throw new InstallException(InstallFailure.GameRunning);
            // O jogo ainda pode estar abrindo: a proteção da partida continua depois da troca, mesmo se ela falhar.
            // Uma troca anterior que parou no meio não precisa terminar: a escolha nova vale no lugar dela.
            var playing = _state.ReadSession() is not null;
            _saves.End(saves);
            try
            {
                _saves.Restore(saves, id);
            }
            finally
            {
                if (playing) _saves.Begin(saves);
            }
        }
        catch (Exception ex) when (Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>O que mudou desde a instalação. Serve para perguntar à pessoa antes de voltar ao original.</summary>
    public IReadOnlyList<string> FindChanges()
    {
        if (Installed is not { } record) return [];
        var changed = record.Files
            .Where(f => RestoreRules.Decide(f, FileHash.ComputeIfExists(Resolve(f.Path))) == RestoreAction.ChangedByUser)
            .Select(f => f.Path);
        var known = record.Files.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. changed, .. FilesInCreatedFolders(record).Where(p => !known.Contains(p))];
    }

    public RestoreReport Uninstall(RestoreMode mode)
    {
        using var _ = _state.Lock();
        if (NeedsRecovery) throw new InstallException(InstallFailure.RecoveryNeeded);
        var record = Installed ?? throw new InstallException(InstallFailure.NotInstalled);
        try
        {
            CheckNotRunning(record, _environment.CloseGrace);
            _state.WritePending(new PendingOperation(PendingKind.Uninstall, mode, record));
            return FinishUninstall(record, mode);
        }
        catch (Exception ex) when (Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>Chamar sempre ao abrir o launcher. Resolve o que uma queda deixou pela metade.</summary>
    public RecoveryResult Recover()
    {
        using var _ = _state.Lock();
        try
        {
            if (File.Exists(ProbePath)) _disk.DeleteFile(ProbePath);
            if (_state.ReadPending() is not { } pending)
            {
                _state.ClearFolder(_state.StagingFolder);
                if (Installed is null) _state.ClearFolder(_state.BackupFolder);
                return RecoveryResult.NothingToDo;
            }

            // Roda ao abrir o launcher: esperar aqui congelaria a tela.
            CheckNotRunning(pending.Record, TimeSpan.Zero);
            if (pending.Kind == PendingKind.Uninstall)
            {
                FinishUninstall(pending.Record, pending.Mode);
                return RecoveryResult.UninstallFinished;
            }

            if (Installed is not null)
            {
                _state.DeletePending();
                _state.ClearFolder(_state.StagingFolder);
                return RecoveryResult.InstallConfirmed;
            }

            Undo(pending.Record, RestoreMode.SetAsideChanged);
            // O diário sai antes dos backups: se cair no meio, sobra lixo, nunca falta de backup.
            _state.DeletePending();
            _state.ClearFolder(_state.StagingFolder);
            _state.ClearFolder(_state.BackupFolder);
            return RecoveryResult.InstallUndone;
        }
        catch (Exception ex) when (Translate(ex) is { } failure)
        {
            throw failure;
        }
    }

    private void CheckEnvironment(InstallPlan plan)
    {
        if (StaysOpen(() => _environment.IsRunning(_game.Resolve(plan.Recipe.Game.Executable)), _environment.CloseGrace)) throw new InstallException(InstallFailure.GameRunning);

        var needed = (plan.TotalBytes * 2) + SpaceMarginBytes;
        foreach (var folder in new[] { _game.Root, _state.Folder })
            if (_environment.FreeBytes(folder) < needed) throw new InstallException(InstallFailure.NotEnoughSpace, needed.ToString(CultureInfo.InvariantCulture));

        // Testar gravando é a única resposta confiável: permissões do Windows têm exceções demais para calcular.
        _disk.Write(ProbePath, Stream.Null);
        _disk.DeleteFile(ProbePath);
    }

    private void CheckNotRunning(InstallRecord record, TimeSpan grace)
    {
        // O executável não está no registro; qualquer .exe na raiz do jogo serve de sinal.
        if (StaysOpen(() => Directory.Exists(record.GameFolder) && Directory.GetFiles(record.GameFolder, "*.exe").Any(_environment.IsRunning), grace))
            throw new InstallException(InstallFailure.GameRunning);
    }

    /// <summary>Quem acabou de fechar o jogo e voltou para cá não deve receber "feche o jogo".</summary>
    private static bool StaysOpen(Func<bool> isOpen, TimeSpan grace)
    {
        var limit = Stopwatch.StartNew();
        while (isOpen())
        {
            if (limit.Elapsed >= grace) return true;
            Thread.Sleep(100);
        }

        return false;
    }

    private InstallRecord Prepare(InstallPlan plan, IReadOnlyDictionary<string, IPackageContents> packages, string? gameBuild, IProgress<double>? progress)
    {
        _disk.CreateDirectory(_state.StagingFolder);
        _disk.CreateDirectory(_state.BackupFolder);
        var now = _time.GetUtcNow();
        var saves = _saves.CopyWhole(plan.Backups, Path.Combine(_state.SavesFolder, now.ToString(SaveKeeper.InstallFormat, CultureInfo.InvariantCulture)));

        var files = new List<FileRecord>();
        var folders = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < plan.Files.Count; i++)
        {
            var file = plan.Files[i];
            var target = _game.Resolve(file.Path);
            if (File.Exists(target + TemporarySuffix)) _disk.DeleteFile(target + TemporarySuffix);

            var staged = Staged(i);
            using (var content = OpenOrigin(file.Origin, packages)) _disk.Write(staged, content);

            string? originalHash = null;
            string? backupName = null;
            if (File.Exists(target))
            {
                backupName = i.ToString(CultureInfo.InvariantCulture);
                originalHash = FileHash.Compute(target);
                var backup = Path.Combine(_state.BackupFolder, backupName);
                _disk.Copy(target, backup);
                if (FileHash.Compute(backup) != originalHash) throw new InstallException(InstallFailure.DiskError, file.Path.Value);
            }

            files.Add(new FileRecord(file.Path.Value, FileHash.Compute(staged), originalHash, backupName));
            AddMissingFolders(file.Path, folders);
            progress?.Report((i + 1) * 0.5 / plan.Files.Count);
        }

        return new InstallRecord(InstallRecord.CurrentVersion, plan.Recipe.Id, _game.Root, gameBuild, now, files, [.. folders], saves);
    }

    private void Apply(InstallRecord record, IProgress<double>? progress)
    {
        foreach (var folder in record.CreatedDirectories) _disk.CreateDirectory(Resolve(folder));
        for (var i = 0; i < record.Files.Count; i++)
        {
            // Resolver de novo a cada arquivo: alguém pode ter criado um link depois do plano.
            Replace(Staged(i), Resolve(record.Files[i].Path));
            progress?.Report(0.5 + ((i + 1) * 0.5 / record.Files.Count));
        }

        foreach (var file in record.Files)
            if (FileHash.ComputeIfExists(Resolve(file.Path)) != file.NewSha256) throw new InstallException(InstallFailure.FileBlocked, file.Path);
    }

    private RestoreReport FinishUninstall(InstallRecord record, RestoreMode mode)
    {
        // Sem o registro, a volta já terminou e só faltava a limpeza.
        var report = Installed is null ? new RestoreReport([], [], _state.SetAsideFolder) : Undo(record, mode);
        _state.DeleteInstalled();
        _state.DeletePending();
        _state.ClearFolder(_state.StagingFolder);
        _state.ClearFolder(_state.BackupFolder);
        return report;
    }

    /// <summary>Pode ser repetido do começo quantas vezes for preciso: decide pelo conteúdo atual de cada arquivo.</summary>
    private RestoreReport Undo(InstallRecord record, RestoreMode mode)
    {
        var kept = new List<string>();
        var setAside = new List<string>();
        var asideRoot = Path.Combine(_state.SetAsideFolder, record.InstalledAt.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));

        foreach (var file in record.Files.Reverse())
        {
            var target = Resolve(file.Path);
            if (File.Exists(target + TemporarySuffix)) _disk.DeleteFile(target + TemporarySuffix);
            var action = RestoreRules.Decide(file, FileHash.ComputeIfExists(target));
            if (action == RestoreAction.ChangedByUser)
            {
                if (mode == RestoreMode.KeepChanged)
                {
                    kept.Add(file.Path);
                    // O original não pode se perder só porque a pessoa quis manter a versão dela.
                    if (file.BackupName is not null) SetAside(Backup(file), asideRoot, Path.Combine("originais", file.Path));
                    continue;
                }

                SetAside(target, asideRoot, file.Path);
                setAside.Add(file.Path);
                action = file.BackupName is null ? RestoreAction.Delete : RestoreAction.RestoreBackup;
            }

            if (action == RestoreAction.Delete) _disk.DeleteFile(target);
            else if (action == RestoreAction.RestoreBackup)
            {
                _disk.CreateDirectory(Path.GetDirectoryName(target)!);
                Replace(Backup(file), target);
            }
        }

        foreach (var path in FilesInCreatedFolders(record).Except(kept, StringComparer.OrdinalIgnoreCase).ToList())
        {
            if (mode == RestoreMode.KeepChanged)
            {
                kept.Add(path);
                continue;
            }

            SetAside(Resolve(path), asideRoot, path);
            _disk.DeleteFile(Resolve(path));
            setAside.Add(path);
        }

        foreach (var folder in record.CreatedDirectories.Reverse()) DeleteEmptyTree(Resolve(folder), mode);
        return new RestoreReport(kept, setAside, asideRoot);
    }

    private void Replace(string source, string target)
    {
        _disk.Copy(source, target + TemporarySuffix);
        _disk.MoveReplace(target + TemporarySuffix, target);
    }

    private void SetAside(string source, string asideRoot, string relative)
    {
        var destination = Path.Combine(asideRoot, relative);
        for (var i = 1; File.Exists(destination); i++) destination = Path.Combine(asideRoot, $"{relative}.{i}");
        _disk.CreateDirectory(Path.GetDirectoryName(destination)!);
        if (string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(destination), StringComparison.OrdinalIgnoreCase))
        {
            // No mesmo disco, mover é instantâneo e não gasta espaço: a pasta pode ter muitos gigabytes da pessoa.
            _disk.MoveReplace(source, destination);
            return;
        }

        try
        {
            _disk.Copy(source, destination);
        }
        catch (IOException) when (File.Exists(destination))
        {
            // Sem isto, cada nova tentativa com o disco cheio deixaria mais um pedaço.
            File.SetAttributes(destination, FileAttributes.Normal);
            File.Delete(destination);
            throw;
        }
    }

    private void DeleteEmptyTree(string folder, RestoreMode mode)
    {
        if (!Directory.Exists(folder)) return;
        // Subpasta vazia criada pelo mod. Links ficam: apagar um link alheio não é desfazer.
        if (mode == RestoreMode.SetAsideChanged)
            foreach (var child in Directory.GetDirectories(folder).Where(d => !GameFolder.IsLink(d))) DeleteEmptyTree(child, mode);
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) _disk.DeleteEmptyDirectory(folder);
    }

    private IEnumerable<string> FilesInCreatedFolders(InstallRecord record)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
        return record.CreatedDirectories
            .Select(Resolve)
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*", options))
            .Select(f => Path.GetRelativePath(_game.Root, f).Replace('\\', '/'))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private void AddMissingFolders(SafeRelativePath file, SortedSet<string> folders)
    {
        for (var i = file.Value.IndexOf('/', StringComparison.Ordinal); i >= 0; i = file.Value.IndexOf('/', i + 1))
        {
            var folder = SafeRelativePath.Parse(file.Value[..i]);
            if (!Directory.Exists(_game.Resolve(folder))) folders.Add(folder.Value);
        }
    }

    internal static Stream OpenOrigin(FileOrigin origin, IReadOnlyDictionary<string, IPackageContents> packages) => origin switch
    {
        PackageFileOrigin p => packages[p.PackageId].Open(p.EntryPath),
        GeneratedOrigin g => new MemoryStream(g.Content.ToArray()),
        _ => throw new InvalidOperationException(origin.GetType().Name),
    };

    private string Staged(int index) => Path.Combine(_state.StagingFolder, index.ToString(CultureInfo.InvariantCulture));

    private string Backup(FileRecord file) => Path.Combine(_state.BackupFolder, file.BackupName!);

    // O registro está em disco e pode ter sido adulterado: passa pela mesma validação de um pacote.
    private string Resolve(string relative) => _game.Resolve(SafeRelativePath.Parse(relative));

    internal static InstallException? Translate(Exception ex) => ex switch
    {
        InstallException known => known,
        UnauthorizedAccessException => new InstallException(InstallFailure.NoPermission, ex.Message, ex),
        UnsafeLinkException link => new InstallException(InstallFailure.UnsafeLink, link.LinkPath, ex),
        InvalidDataException or UnsafeArchiveException => new InstallException(InstallFailure.PackageCorrupt, ex.Message, ex),
        IOException => new InstallException(InstallFailure.DiskError, ex.Message, ex),
        _ => null,
    };
}
