using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Planning;

/// <summary>Tudo que a instalação vai fazer, decidido antes de tocar em qualquer arquivo.</summary>
public sealed record InstallPlan(
    Recipe Recipe,
    IReadOnlyList<PlannedFile> Files,
    IReadOnlyList<BackupPathOperation> Backups,
    long TotalBytes);

public sealed record PlannedFile(SafeRelativePath Path, FileOrigin Origin, bool Overwrites);

public abstract record FileOrigin;

public sealed record PackageFileOrigin(string PackageId, SafeRelativePath EntryPath) : FileOrigin;

/// <summary>Arquivo de configuração calculado pelo plano.</summary>
public sealed record GeneratedOrigin(ReadOnlyMemory<byte> Content) : FileOrigin;

/// <summary>Leitura da pasta do jogo. Implementada fora do Core.</summary>
public interface IGameFiles
{
    bool FileExists(SafeRelativePath path);

    bool DirectoryExists(SafeRelativePath path);

    byte[] ReadAllBytes(SafeRelativePath path);
}

public enum PlanProblemKind
{
    MissingRequiredFile,
    ConflictingFile,
    MissingPackageFile,
    DuplicateTarget,
    ProtectedTarget,
    PathTypeMismatch,
    UnreadableConfig,
}

public sealed record PlanProblem(PlanProblemKind Kind, SafeRelativePath Path, string? Detail = null);

public sealed class PlanException(IReadOnlyList<PlanProblem> problems)
    : Exception("Plano recusado: " + string.Join("; ", problems.Select(p => $"{p.Kind} {p.Path} {p.Detail}".TrimEnd())))
{
    public IReadOnlyList<PlanProblem> Problems { get; } = problems;
}
