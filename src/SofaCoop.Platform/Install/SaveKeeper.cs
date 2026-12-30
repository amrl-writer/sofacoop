using System.Globalization;
using SofaCoop.Core;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Files;

namespace SofaCoop.Platform.Install;

/// <summary>Uma partida que abriu e cujo fim ainda não foi tratado.</summary>
/// <param name="Snapshot">Nome da pasta com os saves de antes dela.</param>
public sealed record PlaySession(string Snapshot);

/// <summary>Copia saves para a pasta de estado e devolve só o que sumiu. Nunca grava por cima de um save que existe.</summary>
internal sealed class SaveKeeper(StateStore state, GameFolder game, IDisk disk, InstallEnvironment environment, TimeProvider time)
{
    /// <summary>A cópia feita na instalação fica fora desta conta e nunca é apagada.</summary>
    public const int SnapshotsKept = 10;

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

    /// <summary>Guarda os saves antes de o jogo abrir.</summary>
    public void Begin(IReadOnlyList<BackupPathOperation> operations)
    {
        var name = time.GetUtcNow().ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        var snapshot = Path.Combine(SessionsFolder, name);
        try
        {
            Copy(operations, snapshot);
        }
        catch
        {
            // Pela metade, ela ocuparia o lugar de uma cópia boa.
            TryDelete(snapshot);
            throw;
        }

        state.WriteSession(new PlaySession(name));
        if (!Directory.Exists(SessionsFolder)) return;
        foreach (var old in Directory.GetDirectories(SessionsFolder).Where(d => Path.GetFileName(d) != name).OrderDescending(StringComparer.Ordinal).Skip(SnapshotsKept - 1))
            TryDelete(old);
    }

    /// <summary>Põe de volta os saves que existiam antes da partida e sumiram durante ela.</summary>
    /// <returns>Quantos arquivos voltaram.</returns>
    public int End(IReadOnlyList<BackupPathOperation> operations)
    {
        if (state.ReadSession() is not { } session) return 0;
        // O registro está em disco e pode ter sido adulterado: só vale o nome de uma pasta nossa.
        var snapshot = Path.Combine(SessionsFolder, Path.GetFileName(session.Snapshot ?? ""));
        var returned = 0;
        foreach (var (root, operation, folder) in Places(operations.Where(o => o.RestoreDeleted), snapshot))
        {
            if (File.Exists(folder)) PutBack(folder, root.Resolve(operation.Path));
            else if (Directory.Exists(folder))
                foreach (var file in FilesIn(folder))
                {
                    try
                    {
                        PutBack(file, root.Resolve(operation.Path.Append(Path.GetRelativePath(folder, file))));
                    }
                    catch (UnsafePathException)
                    {
                        // Nome que o launcher não grava: continua na cópia e não segura os outros.
                    }
                }
        }

        state.DeleteSession();
        return returned;

        void PutBack(string saved, string target)
        {
            if (File.Exists(target) || Directory.Exists(target)) return;
            disk.CreateDirectory(Path.GetDirectoryName(target)!);
            // De uma vez: uma queda no meio não pode deixar meio save com o nome do inteiro.
            var temporary = target + Installer.TemporarySuffix;
            disk.Copy(saved, temporary);
            try
            {
                disk.MoveNew(temporary, target);
                returned++;
            }
            catch (IOException) when (File.Exists(target))
            {
                // A Steam ou o jogo devolveu o arquivo neste instante: o deles vale.
                disk.DeleteFile(temporary);
            }
        }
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
            if (!Directory.Exists(entry)) yield return entry;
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
            if (Directory.Exists(folder)) Delete(folder);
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
