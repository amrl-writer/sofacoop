using System.Globalization;
using SofaCoop.Core;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Install;

/// <summary>Uma partida que abriu e cujo fim ainda não foi tratado.</summary>
/// <param name="Snapshot">Nome da pasta com os saves de antes dela.</param>
public sealed record PlaySession(string Snapshot);

/// <param name="FromInstall">Feita ao instalar o coop, e não antes de uma partida.</param>
public sealed record SaveCopy(string Id, DateTimeOffset When, bool FromInstall);

/// <summary>Copia saves para a pasta de estado. Sozinho, só devolve o que sumiu ou ficou sem conteúdo; por cima de um save bom, só quando a pessoa pede.</summary>
internal sealed class SaveKeeper(StateStore state, GameFolder game, IDisk disk, InstallEnvironment environment, TimeProvider time)
{
    /// <summary>A cópia feita na instalação fica fora desta conta e nunca é apagada.</summary>
    public const int SnapshotsKept = 10;

    public const string InstallFormat = "yyyyMMdd-HHmmss";
    private static readonly TimeSpan KeepAllAfterSwap = TimeSpan.FromDays(7);
    private const string PartialSuffix = ".parcial";
    private const string SessionFormat = "yyyyMMdd-HHmmss-fff";

    private string SessionsFolder => Path.Combine(state.SavesFolder, "partidas");

    public List<string> Copy(IEnumerable<BackupPathOperation> operations, string destination)
    {
        var result = new List<string>();
        foreach (var (root, operation, folder) in Places(operations, destination))
        {
            string source;
            try
            {
                source = root.Resolve(operation.Path);
                if (operation.Root == BackupRoot.SteamCloud) CheckReadable(source);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UnsafeLinkException && operation.Root == BackupRoot.SteamCloud)
            {
                // Seguir sem o backup arriscaria o save. A causa comum é a Steam estar gravando nele.
                throw new InstallException(InstallFailure.CloudSaveBusy, ex.Message, ex);
            }

            if (File.Exists(source)) CopyInto(source, folder);
            else if (Directory.Exists(source))
                foreach (var file in FilesIn(source)) CopyInto(file, Path.Combine(folder, Path.GetRelativePath(source, file)));
            else continue; // A pessoa ainda não jogou: não há save para guardar.

            result.Add(folder);
        }

        return result;
    }

    /// <summary>Copia com um nome provisório e só dá o nome final à cópia completa. Uma queda no meio não deixa metade passando por save bom.</summary>
    public List<string> CopyWhole(IEnumerable<BackupPathOperation> operations, string destination)
    {
        var partial = destination + PartialSuffix;
        List<string> copied;
        try
        {
            TryDelete(partial);
            copied = Copy(operations, partial);
            if (!Directory.Exists(partial)) return []; // Sem save, ou só pastas vazias.
            if (Directory.Exists(destination)) TryDelete(destination);
            disk.MoveDirectory(partial, destination);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }

        return [.. copied.Select(c => destination + c[partial.Length..])];
    }

    /// <summary>Guarda os saves antes de o jogo abrir.</summary>
    public void Begin(IReadOnlyList<BackupPathOperation> operations)
    {
        state.WriteSession(new PlaySession(TakeSnapshot(operations)));
        if (!Directory.Exists(SessionsFolder)) return;
        foreach (var rest in Directory.GetDirectories(state.SavesFolder, "*" + PartialSuffix).Concat(Directory.GetDirectories(SessionsFolder, "*" + PartialSuffix))) TryDelete(rest);
        // Quem está testando qual save é o bom, jogando entre uma troca e outra, não pode perder os que ainda não testou.
        if (DateTimeOffset.TryParseExact(state.ReadLastSwap()?.Snapshot, SessionFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var swap) && (time.GetUtcNow() - swap).Duration() < KeepAllAfterSwap) return;
        var current = state.ReadSession()?.Snapshot;
        foreach (var (folder, _) in Copies().Where(c => !c.Copy.FromInstall && c.Copy.Id != current).OrderByDescending(c => c.Copy.When).Skip(SnapshotsKept - 1).ToList()) TryDelete(folder);
    }

    private string Now => time.GetUtcNow().ToString(SessionFormat, CultureInfo.InvariantCulture);

    private string TakeSnapshot(IReadOnlyList<BackupPathOperation> operations)
    {
        var name = Now;
        var destination = Path.Combine(SessionsFolder, name);
        // Repetir uma cópia igual empurraria para fora uma diferente. Ela só passa a ser a mais nova.
        if (Copies().Where(c => !c.Copy.FromInstall).OrderByDescending(c => c.Copy.When).Select(c => c.Folder).FirstOrDefault(f => IsCurrent(operations, f)) is { } same)
        {
            if (!Directory.Exists(destination)) disk.MoveDirectory(same, destination);
        }
        else CopyWhole(operations, destination);
        return name;
    }

    /// <summary>Antes de uma troca: guarda o save de agora, se ele ainda não estiver em nenhuma cópia.</summary>
    private void KeepCurrent(IReadOnlyList<BackupPathOperation> operations)
    {
        if (!Copies().Any(c => IsCurrent(operations, c.Folder))) TakeSnapshot(operations);
    }

    private bool IsCurrent(IReadOnlyList<BackupPathOperation> operations, string folder)
    {
        try
        {
            var saved = Files(operations, folder).DistinctBy(f => f.Target, StringComparer.OrdinalIgnoreCase).ToDictionary(f => f.Target, f => f.Saved, StringComparer.OrdinalIgnoreCase);
            var now = Files(operations, "").Select(f => f.Target).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return saved.Count == now.Count
                && now.All(f => saved.TryGetValue(f, out var copy) && new FileInfo(copy).Length == new FileInfo(f).Length)
                && now.All(f => FileHash.Compute(f) == FileHash.Compute(saved[f]));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UnsafeLinkException)
        {
            // Sem conseguir comparar, copia. Se o problema for de verdade, é a cópia que avisa.
            return false;
        }
    }

    /// <summary>Põe de volta os saves de antes da partida que sumiram ou ficaram sem conteúdo durante ela.</summary>
    /// <param name="everything">Ninguém jogou, foi só o teste automático: volta tudo que mudou.</param>
    /// <returns>Quantos arquivos voltaram.</returns>
    public int End(IReadOnlyList<BackupPathOperation> operations, bool everything = false)
    {
        if (state.ReadSession() is not { } session) return 0;
        // O registro está em disco e pode ter sido adulterado: só vale o nome de uma pasta nossa.
        var snapshot = Path.Combine(SessionsFolder, Path.GetFileName(session.Snapshot ?? ""));
        var returned = 0;
        foreach (var (operation, saved, target) in Files(operations, snapshot))
        {
            var lost = File.Exists(target)
                ? everything ? FileHash.Compute(target) != FileHash.Compute(saved) : !HasContent(target) && HasContent(saved)
                : (everything || operation.RestoreDeleted) && !Directory.Exists(target);
            if (lost) PutBack(saved, target);
        }

        state.DeleteSession();
        return returned;

        void PutBack(string saved, string target)
        {
            var missing = !File.Exists(target);
            disk.CreateDirectory(Path.GetDirectoryName(target)!);
            // De uma vez: uma queda no meio não pode deixar meio save com o nome do inteiro.
            var temporary = target + Installer.TemporarySuffix;
            // A sobra de uma tentativa anterior pode ser só leitura.
            if (File.Exists(temporary)) disk.DeleteFile(temporary);
            disk.Copy(saved, temporary);
            try
            {
                if (missing) disk.MoveNew(temporary, target);
                else disk.MoveReplace(temporary, target);
                returned++;
            }
            catch (IOException) when (missing && File.Exists(target))
            {
                // A Steam ou o jogo devolveu o arquivo neste instante: o deles vale.
                disk.DeleteFile(temporary);
            }
        }
    }

    /// <summary>As cópias que são diferentes entre si e do save de agora, da mais nova para a mais antiga.</summary>
    public IReadOnlyList<SaveCopy> List(IReadOnlyList<BackupPathOperation> operations)
    {
        var result = new List<SaveCopy>();
        var hashes = new Dictionary<(string, long, DateTime), string>();
        var seen = new HashSet<string> { "", Fingerprint(Files(operations, "").Select(f => (f.Target, f.Target)), hashes) };
        foreach (var (folder, copy) in Copies().OrderByDescending(c => c.Copy.When))
        {
            if (seen.Add(Fingerprint(Files(operations, folder).Select(f => (f.Target, f.Saved)), hashes))) result.Add(copy);
        }

        return result;
    }

    public bool HasCopies => Copies().Any();

    /// <summary>Troca o save de agora pelo da cópia. O de agora vira uma cópia antes. Arquivo que não está na cópia fica onde está.</summary>
    public void Restore(IReadOnlyList<BackupPathOperation> operations, string id)
    {
        if (!Copies().Any(c => c.Copy.Id == id)) throw new InstallException(InstallFailure.SaveCopyMissing);
        state.WriteLastSwap(new PlaySession(Now));
        KeepCurrent(operations);
        state.WriteRestore(new PlaySession(id));
        Apply(operations, id);
    }

    /// <summary>Repete do começo uma troca que caiu no meio, para não sobrar mistura de dois saves.</summary>
    public void FinishRestore(IReadOnlyList<BackupPathOperation> operations)
    {
        if (state.ReadRestore() is not { } pending) return;
        // A pessoa pode ter jogado por fora depois da queda: o que está lá agora também fica guardado.
        KeepCurrent(operations);
        Apply(operations, pending.Snapshot);
    }

    private void Apply(IReadOnlyList<BackupPathOperation> operations, string id)
    {
        try
        {
            foreach (var (folder, _) in Copies().Where(c => c.Copy.Id == id).ToList())
            {
                foreach (var (_, saved, target) in Files(operations, folder))
                {
                    disk.CreateDirectory(Path.GetDirectoryName(target)!);
                    var temporary = target + Installer.TemporarySuffix;
                    // Gravar em vez de copiar deixa a data de hoje: para a nuvem da Steam, este é o mais novo.
                    using (var content = File.OpenRead(saved)) disk.Write(temporary, content);
                    disk.MoveReplace(temporary, target);
                }
            }

            state.DeleteRestore();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UnsafeLinkException)
        {
            throw new InstallException(InstallFailure.SaveSwapPending, ex.Message, ex);
        }
    }

    private IEnumerable<(string Folder, SaveCopy Copy)> Copies()
    {
        foreach (var (parent, format, original) in new[] { (SessionsFolder, SessionFormat, false), (state.SavesFolder, InstallFormat, true) })
        {
            if (!Directory.Exists(parent)) continue;
            foreach (var folder in Directory.GetDirectories(parent))
            {
                var name = Path.GetFileName(folder);
                if (DateTimeOffset.TryParseExact(name, format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when)) yield return (folder, new SaveCopy(name, when, original));
            }
        }
    }

    /// <summary>Cada arquivo de uma cópia e o lugar dele no jogo. Sem cópia, os arquivos de agora.</summary>
    private IEnumerable<(BackupPathOperation Operation, string Saved, string Target)> Files(IEnumerable<BackupPathOperation> operations, string copy)
    {
        foreach (var (root, operation, inCopy) in Places(operations, copy))
        {
            var place = root.Resolve(operation.Path);
            var folder = copy.Length == 0 ? place : inCopy;
            if (File.Exists(folder)) yield return (operation, folder, place);
            else if (Directory.Exists(folder))
            {
                foreach (var file in FilesIn(folder))
                {
                    string target;
                    try
                    {
                        target = root.Resolve(operation.Path.Append(Path.GetRelativePath(folder, file)));
                    }
                    catch (UnsafePathException)
                    {
                        // Nome que o launcher não grava: continua na cópia e não segura os outros.
                        continue;
                    }

                    yield return (operation, file, target);
                }
            }
        }
    }

    /// <summary>Compara o conteúdo. A cópia mantém a data do original, então o mesmo arquivo só é lido uma vez.</summary>
    private static string Fingerprint(IEnumerable<(string Name, string File)> files, Dictionary<(string, long, DateTime), string> hashes) =>
        string.Join('|', files.Select(f =>
        {
            var info = new FileInfo(f.File);
            var key = (f.Name, info.Length, info.LastWriteTimeUtc);
            if (!hashes.TryGetValue(key, out var hash)) hashes[key] = hash = FileHash.Compute(f.File);
            return $"{f.Name}*{hash}";
        }).Distinct().Order(StringComparer.OrdinalIgnoreCase));

    /// <summary>Vazio ou só com zeros é o que sobra quando o jogo ou o computador cai no meio de uma gravação.</summary>
    private static bool HasContent(string file)
    {
        using var content = File.OpenRead(file);
        var buffer = new byte[64 * 1024];
        for (int read; (read = content.Read(buffer)) > 0;)
            if (buffer.AsSpan(0, read).ContainsAnyExcept((byte)0)) return true;
        return false;
    }

    private IEnumerable<(GameFolder Root, BackupPathOperation Operation, string Folder)> Places(IEnumerable<BackupPathOperation> operations, string destination) =>
        from operation in operations
        from root in operation.Root == BackupRoot.Game ? [game] : environment.BackupRootFolders(operation.Root).Where(Directory.Exists).Select(f => new GameFolder(f))
            // Contas diferentes têm os mesmos nomes de arquivo.
        let account = operation.Root == BackupRoot.SteamCloud ? Path.GetFileName(root.Root) : ""
        select (root, operation, Path.Combine(destination, operation.Root.ToString(), account, operation.Path.Value));

    /// <summary>Um atalho de pasta deixaria saves de fora sem ninguém saber, então ele é recusado.</summary>
    private static IEnumerable<string> FilesIn(string folder)
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
        {
            if (GameFolder.IsLink(entry)) throw new UnsafeLinkException(entry);
            if (!Directory.Exists(entry))
            {
                // Registro do jogo, controle da Steam e sobra de uma troca interrompida não são save.
                if (!entry.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && !entry.EndsWith(Installer.TemporarySuffix, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(entry) != "steam_autocloud.vdf") yield return entry;
            }
            else
                foreach (var file in FilesIn(entry)) yield return file;
        }
    }

    /// <summary>Separado da cópia, para disco cheio não aparecer como save em uso.</summary>
    private static void CheckReadable(string source)
    {
        foreach (var file in File.Exists(source) ? [source] : Directory.Exists(source) ? FilesIn(source) : [])
            using (File.OpenHandle(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
    }

    private void CopyInto(string source, string destination)
    {
        disk.CreateDirectory(Path.GetDirectoryName(destination)!);
        disk.Copy(source, destination);
    }

    private void TryDelete(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            // Perde o nome de cópia boa antes de começar a ser apagada.
            var leaving = folder.EndsWith(PartialSuffix, StringComparison.Ordinal) ? folder : folder + PartialSuffix;
            if (leaving != folder) disk.MoveDirectory(folder, leaving);
            Delete(leaving);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sobra uma cópia velha: não impede de jogar.
        }
    }

    private void Delete(string folder)
    {
        foreach (var file in Directory.GetFiles(folder)) disk.DeleteFile(file);
        foreach (var child in Directory.GetDirectories(folder)) Delete(child);
        disk.DeleteEmptyDirectory(folder);
    }
}
