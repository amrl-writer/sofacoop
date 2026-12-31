using System.Text.Json;
using System.Text.Json.Serialization;

namespace SofaCoop.Core.Recipes;

public sealed record Recipe(
    int SchemaVersion,
    string Id,
    GameInfo Game,
    CoopMode Mode,
    PlayerRange Players,
    IReadOnlyList<string> TestedGameBuilds,
    RecipeStatus Status,
    LaunchInfo Launch,
    IReadOnlyList<RecipePackage> Packages)
{
    /// <summary>Por que a receita está bloqueada. Obrigatório quando <see cref="Status"/> é broken.</summary>
    public string? StatusReason { get; init; }

    /// <summary>Data em que uma pessoa jogou com esta receita. Obrigatória quando é verified.</summary>
    public DateOnly? VerifiedOn { get; init; }

    /// <summary>Obrigatória, e só permitida, em <see cref="CoopMode.Standalone"/>.</summary>
    public RecipeCategory? Category { get; init; }

    /// <summary>Obrigatória, e só permitida, em <see cref="CoopMode.Standalone"/>. Nos mods, quem diz é o <see cref="Mode"/>.</summary>
    public ScreenKind? Screen { get; init; }

    /// <summary>Como a tela fica para quem joga.</summary>
    [JsonIgnore]
    public ScreenKind PlayersSee => Mode switch
    {
        CoopMode.NativeSplitscreen => ScreenKind.Split,
        CoopMode.SharedScreen => ScreenKind.Together,
        CoopMode.DualInstance => ScreenKind.Windows,
        _ => Screen ?? ScreenKind.Varies,
    };

    /// <summary>Verificações e backups feitos antes de qualquer pacote.</summary>
    public IReadOnlyList<RecipeOperation> Prepare { get; init; } = [];

    /// <summary>Instruções curtas para os jogadores, na ordem.</summary>
    public IReadOnlyList<string> HowToPlay { get; init; } = [];
}

/// <param name="SteamAppId">Zero em programa avulso, que não vem da Steam.</param>
public sealed record GameInfo(string Name, uint SteamAppId, SafeRelativePath Executable);

public sealed record PlayerRange(int Min, int Max);

/// <param name="Kind">Como abrir o jogo com o mod.</param>
public sealed record LaunchInfo(LaunchKind Kind)
{
    /// <summary>Iniciador do próprio mod, dentro da pasta do jogo. Só para <see cref="LaunchKind.ModLauncher"/>.</summary>
    public SafeRelativePath? Path { get; init; }

    /// <summary>Argumentos de cada cópia, com os campos de <see cref="Launch.InstanceArguments"/>. Só para <see cref="LaunchKind.MultiInstance"/>.</summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>Onde o mod guarda a divisão da tela. Só para <see cref="LaunchKind.Steam"/>.</summary>
    public LayoutSetting? Layout { get; init; }

    /// <summary>
    /// Quando foi medido, no jogo real, que mouse, teclado e controle de um jogador não mexem na tela do outro (ADR 0017).
    /// Sem isso, receita de <see cref="LaunchKind.MultiInstance"/> só existe bloqueada.
    /// </summary>
    public DateOnly? InputIsolatedOn { get; init; }

    /// <summary>Uma pasta de jogo por pessoa. Só para <see cref="LaunchKind.MultiInstance"/>.</summary>
    public CopySetup? Copies { get; init; }

    /// <summary>Como o launcher testa o coop sozinho antes da primeira partida (ADR 0020).</summary>
    public SelfTest? SelfTest { get; init; }

    public bool NeedsPhotonAppId => Arguments.Any(a => a.Contains("{photonAppId}", StringComparison.Ordinal));
}

/// <summary>Um valor da configuração do mod, escrito antes de abrir o jogo se a pessoa escolheu a divisão (ADR 0013).</summary>
/// <param name="Standard">Valor para dois lado a lado.</param>
/// <param name="Alternate">Valor para um em cima do outro.</param>
public sealed record LayoutSetting(SafeRelativePath File, string Section, string Key, string Standard, string Alternate);

public sealed record RecipePackage(
    string Id,
    PackageSource Source,
    string Ref,
    string Author,
    string Sha256,
    long SizeBytes,
    IReadOnlyList<RecipeOperation> Install);

public enum CoopMode
{
    [JsonStringEnumMemberName("native-splitscreen")] NativeSplitscreen,
    [JsonStringEnumMemberName("dual-instance")] DualInstance,

    /// <summary>O mod põe mais gente na mesma imagem, sem dividir.</summary>
    [JsonStringEnumMemberName("shared-screen")] SharedScreen,

    /// <summary>Programa completo, instalado numa pasta do próprio launcher.</summary>
    [JsonStringEnumMemberName("standalone")] Standalone,
}

public enum ScreenKind
{
    [JsonStringEnumMemberName("split")] Split,
    [JsonStringEnumMemberName("together")] Together,

    /// <summary>Uma cópia do jogo por pessoa, lado a lado.</summary>
    [JsonStringEnumMemberName("windows")] Windows,

    /// <summary>Emulador: cada jogo é de um jeito.</summary>
    [JsonStringEnumMemberName("varies")] Varies,
}

public enum RecipeCategory
{
    [JsonStringEnumMemberName("recomp")] Recomp,
    [JsonStringEnumMemberName("emulator")] Emulator,
    [JsonStringEnumMemberName("free")] Free,
}

public enum RecipeStatus
{
    [JsonStringEnumMemberName("experimental")] Experimental,
    [JsonStringEnumMemberName("verified")] Verified,
    [JsonStringEnumMemberName("broken")] Broken,
}

public enum LaunchKind
{
    [JsonStringEnumMemberName("steam")] Steam,
    [JsonStringEnumMemberName("modLauncher")] ModLauncher,

    /// <summary>Abre o executável do jogo uma vez por jogador.</summary>
    [JsonStringEnumMemberName("multiInstance")] MultiInstance,
}

public enum PackageSource
{
    [JsonStringEnumMemberName("thunderstore")] Thunderstore,
    [JsonStringEnumMemberName("github")] GitHub,
    [JsonStringEnumMemberName("nexus")] Nexus,
}

/// <summary>Lista fechada de operações. Incluir uma nova exige ADR.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "op", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(ExtractOperation), "extract")]
[JsonDerivedType(typeof(CopyOperation), "copy")]
[JsonDerivedType(typeof(WriteIniOperation), "writeIni")]
[JsonDerivedType(typeof(WriteJsonOperation), "writeJson")]
[JsonDerivedType(typeof(RequireFileOperation), "requireFile")]
[JsonDerivedType(typeof(ConflictFileOperation), "conflictFile")]
[JsonDerivedType(typeof(BackupPathOperation), "backupPath")]
public abstract record RecipeOperation;

/// <summary>Extrai o conteúdo de uma pasta do pacote, sem a pasta em si.</summary>
public sealed record ExtractOperation(SafeRelativePath From, SafeRelativePath To) : RecipeOperation;

/// <summary>Copia um único arquivo do pacote.</summary>
public sealed record CopyOperation(SafeRelativePath From, SafeRelativePath To) : RecipeOperation;

public sealed record WriteIniOperation(SafeRelativePath File, string Section, string Key, string Value) : RecipeOperation;

/// <param name="File">Arquivo JSON dentro da pasta do jogo.</param>
/// <param name="Path">Chaves, da raiz até o valor.</param>
/// <param name="Value">Texto, número ou booleano.</param>
public sealed record WriteJsonOperation(SafeRelativePath File, IReadOnlyList<string> Path, JsonElement Value) : RecipeOperation;

public sealed record RequireFileOperation(SafeRelativePath Path) : RecipeOperation;

public sealed record ConflictFileOperation(SafeRelativePath Path, string Reason) : RecipeOperation;

/// <param name="RestoreDeleted">Save que existia antes da partida e sumiu durante ela volta sozinho. Para jogo que apaga o save quando a pessoa perde.</param>
public sealed record BackupPathOperation(BackupRoot Root, SafeRelativePath Path, bool RestoreDeleted = false) : RecipeOperation;

public enum BackupRoot
{
    [JsonStringEnumMemberName("game")] Game,
    [JsonStringEnumMemberName("documents")] Documents,
    [JsonStringEnumMemberName("roamingAppData")] RoamingAppData,
    [JsonStringEnumMemberName("localAppData")] LocalAppData,
    [JsonStringEnumMemberName("localLowAppData")] LocalLowAppData,

    /// <summary>Saves que a Steam guarda para a nuvem, de cada conta usada neste computador. O caminho começa no número do jogo.</summary>
    [JsonStringEnumMemberName("steamCloud")] SteamCloud,
}
