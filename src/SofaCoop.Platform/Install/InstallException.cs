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
    PackageCorrupt,
    DiskError,

    /// <summary>Não deu para copiar o save que a Steam guarda para a nuvem.</summary>
    CloudSaveBusy,

    /// <summary>Falhou e não deu para desfazer agora. O diário continua lá para a próxima abertura.</summary>
    RollbackPending,
}

public sealed class InstallException(InstallFailure failure, string? detail = null, Exception? inner = null)
    : Exception($"{failure}: {detail}", inner)
{
    public InstallFailure Failure { get; } = failure;
    public string? Detail { get; } = detail;
}
