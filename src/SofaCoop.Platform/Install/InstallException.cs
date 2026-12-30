namespace SofaCoop.Platform.Install;

public enum InstallFailure
{
    GameRunning,
    NotEnoughSpace,
    NoPermission,
    AlreadyInstalled,
    NotInstalled,
    RecoveryNeeded,
    Busy,

    /// <summary>Um arquivo sumiu ou mudou logo depois de gravado, o que costuma ser o antivírus.</summary>
    FileBlocked,
    UnsafeLink,

    /// <summary>O disco do jogo não aceita a mesma informação em duas pastas (exFAT, FAT32).</summary>
    NoHardLinks,
    PackageCorrupt,
    DiskError,

    /// <summary>Não deu para copiar o save que a Steam guarda para a nuvem.</summary>
    CloudSaveBusy,

    /// <summary>A cópia escolhida não está mais na pasta do launcher.</summary>
    SaveCopyMissing,

    /// <summary>A troca de save parou no meio e será terminada depois.</summary>
    SaveSwapPending,

    /// <summary>Falhou e não deu para desfazer agora. O diário continua lá para a próxima abertura.</summary>
    RollbackPending,
}

public sealed class InstallException(InstallFailure failure, string? detail = null, Exception? inner = null)
    : Exception($"{failure}: {detail}", inner)
{
    public InstallFailure Failure { get; } = failure;
    public string? Detail { get; } = detail;
}
