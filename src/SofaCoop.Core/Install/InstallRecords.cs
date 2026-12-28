namespace SofaCoop.Core.Install;

/// <summary>Um arquivo que o launcher grava, com o necessário para desfazer.</summary>
/// <param name="OriginalSha256">Nulo quando o arquivo não existia.</param>
/// <param name="BackupName">Nome do backup na pasta de estado. Nulo quando não havia original.</param>
public sealed record FileRecord(string Path, string NewSha256, string? OriginalSha256, string? BackupName);

/// <summary>
/// Diário gravado antes da primeira mudança. Contém tudo que será feito, então o desfazer
/// não depende de saber em que ponto a instalação parou: compara cada arquivo com os hashes.
/// </summary>
/// <param name="CreatedDirectories">Pastas que não existiam, da mais rasa para a mais funda.</param>
public sealed record InstallRecord(
    int Version,
    string RecipeId,
    string GameFolder,
    string? GameBuild,
    DateTimeOffset InstalledAt,
    IReadOnlyList<FileRecord> Files,
    IReadOnlyList<string> CreatedDirectories,
    IReadOnlyList<string> SaveBackups)
{
    public const int CurrentVersion = 1;
}

public enum RestoreAction
{
    /// <summary>Já está como antes da instalação.</summary>
    None,
    Delete,
    RestoreBackup,

    /// <summary>A pessoa ou o jogo mudou o arquivo depois da instalação.</summary>
    ChangedByUser,
}

public static class RestoreRules
{
    /// <param name="currentSha256">Nulo quando o arquivo não existe agora.</param>
    public static RestoreAction Decide(FileRecord file, string? currentSha256)
    {
        if (currentSha256 == file.OriginalSha256) return RestoreAction.None;
        if (currentSha256 is null) return RestoreAction.RestoreBackup;
        if (currentSha256 != file.NewSha256) return RestoreAction.ChangedByUser;
        return file.OriginalSha256 is null ? RestoreAction.Delete : RestoreAction.RestoreBackup;
    }
}
