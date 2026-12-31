using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SofaCoop.Core.Launch;

namespace SofaCoop.Core.Recipes;

/// <summary>Lê uma receita como dado hostil: campo desconhecido, duplicado ou ausente é erro.</summary>
public static partial class RecipeReader
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxBytes = 256 * 1024;
    public const long MaxPackageBytes = 2L * 1024 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        AllowOutOfOrderMetadataProperties = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = 16,
        Converters = { new SafeRelativePathConverter(), new JsonStringEnumConverter(null, allowIntegerValues: false) },
    };

    public static Recipe Read(ReadOnlySpan<byte> utf8Json)
    {
        if (utf8Json.Length > MaxBytes) throw new RecipeException([$"passa de {MaxBytes} bytes"]);
        Recipe recipe;
        try
        {
            recipe = JsonSerializer.Deserialize<Recipe>(utf8Json, Options)
                ?? throw new RecipeException(["o arquivo contém null"]);
        }
        catch (Exception ex) when (ex is JsonException or UnsafePathException or NotSupportedException)
        {
            throw new RecipeException(ex.Message, ex);
        }

        var problems = Validate(recipe).ToList();
        return problems.Count == 0 ? recipe : throw new RecipeException(problems);
    }

    private static IEnumerable<string> Validate(Recipe r)
    {
        if (r.SchemaVersion != CurrentSchemaVersion) yield return $"schemaVersion {r.SchemaVersion} não é suportado";
        if (!IdPattern().IsMatch(r.Id)) yield return "id deve ter só letras minúsculas, números e hífen";
        if (string.IsNullOrWhiteSpace(r.Game.Name)) yield return "game.name vazio";
        var standalone = r.Mode == CoopMode.Standalone;
        if (r.Game.SteamAppId == 0 != standalone) yield return "game.steamAppId deve ser zero só em standalone";
        if (r.Category is null == standalone) yield return "category é obrigatória em standalone e proibida fora dele";
        if (r.Screen is null == standalone) yield return "screen é obrigatória em standalone e proibida fora dele";
        if (standalone && r.Status != RecipeStatus.Broken && (r.Launch.Kind != LaunchKind.ModLauncher || r.Launch.Path != r.Game.Executable))
            yield return "standalone abre o próprio game.executable, por modLauncher";
        if (r.Launch.Kind == LaunchKind.MultiInstance ? r.Launch.Arguments.Count == 0 && r.Launch.Copies is null : r.Launch.Arguments.Count > 0)
            yield return "launch.arguments só vale para multiInstance, e é obrigatório nele quando não há copies";
        if (r.Launch.Copies is { } copies)
        {
            if (r.Launch.Kind != LaunchKind.MultiInstance) yield return "launch.copies só vale para multiInstance";
            foreach (var problem in copies.FindProblems()) yield return problem;
            // Nas outras, a cópia de segurança seria a do jogo normal, e o save do coop ficaria sem nenhuma.
            if (r.Prepare.Concat(r.Packages.SelectMany(p => p.Install)).OfType<BackupPathOperation>().Any(b => b.Root is not (BackupRoot.RoamingAppData or BackupRoot.LocalAppData or BackupRoot.LocalLowAppData)))
                yield return "com copies, backupPath só vale para as pastas AppData";
        }

        if (r.Launch.Kind == LaunchKind.MultiInstance && (r.Mode != CoopMode.DualInstance || r.Players.Max > InstanceLayout.MaxInstances))
            yield return "multiInstance exige mode dual-instance e no máximo 4 jogadores";
        if (r.Launch.Kind == LaunchKind.MultiInstance && r.Status != RecipeStatus.Broken && r.Launch.InputIsolatedOn is null)
            yield return "multiInstance exige launch.inputIsolatedOn: sem isolamento medido, a receita fica broken";
        if (r.Launch.Kind != LaunchKind.MultiInstance && r.Launch.InputIsolatedOn is not null) yield return "launch.inputIsolatedOn só vale para multiInstance";
        if (r.Launch.SelfTest is { } test)
        {
            foreach (var problem in test.FindProblems(r.Launch.Kind)) yield return problem;
            // Sem pasta própria, os botões do teste mexeriam no save de verdade.
            if (r.Launch.Kind == LaunchKind.MultiInstance && r.Launch.Copies is null) yield return "selfTest no multiInstance exige copies";
        }

        if (r.Launch.Layout is { } layout)
        {
            if (r.Launch.Kind != LaunchKind.Steam) yield return "launch.layout só vale para steam";
            // Escrito fora da instalação: fica preso à pasta de configuração dos mods.
            if (!ModConfigPattern().IsMatch(layout.File.Value)) yield return "launch.layout só escreve em BepInEx/config/*.cfg";
            if (!IsIniEntry(layout.Section, layout.Key, layout.Standard) || !IsSingleLine(layout.Alternate)) yield return "launch.layout com seção, chave ou valor inválido";
        }

        foreach (var argument in r.Launch.Arguments.Where(a => !InstanceArguments.IsValid(a))) yield return $"argumento inválido: {argument}";
        if (!IsExe(r.Game.Executable)) yield return "game.executable deve ser um .exe";
        if (r.Players.Min < 2 || r.Players.Max < r.Players.Min || r.Players.Max > 8) yield return "players fora da faixa";
        if (r.TestedGameBuilds.Any(b => !BuildPattern().IsMatch(b))) yield return "testedGameBuilds deve ter só números de build";
        if (r.Status == RecipeStatus.Broken && string.IsNullOrWhiteSpace(r.StatusReason)) yield return "broken exige statusReason";
        if (r.Status == RecipeStatus.Verified && (r.VerifiedOn is null || r.TestedGameBuilds.Count == 0))
            yield return "verified exige verifiedOn e testedGameBuilds";
        if (r.Launch.Kind == LaunchKind.ModLauncher ? r.Launch.Path is null || !IsExe(r.Launch.Path) : r.Launch.Path is not null)
            yield return "launch.path só vale para modLauncher e deve ser um .exe";
        if (r.Packages.Count == 0 && r.Status != RecipeStatus.Broken) yield return "sem pacotes";
        if (r.Packages.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != r.Packages.Count) yield return "pacote com id repetido";
        if (r.Prepare.Any(o => o is not (RequireFileOperation or ConflictFileOperation or BackupPathOperation)))
            yield return "prepare só aceita requireFile, conflictFile e backupPath";

        foreach (var package in r.Packages)
        {
            if (!IdPattern().IsMatch(package.Id)) yield return $"pacote com id inválido: {package.Id}";
            if (string.IsNullOrWhiteSpace(package.Author)) yield return $"{package.Id}: author vazio";
            if (!Sha256Pattern().IsMatch(package.Sha256)) yield return $"{package.Id}: sha256 deve ter 64 dígitos hexadecimais minúsculos";
            if (package.SizeBytes is <= 0 or > MaxPackageBytes) yield return $"{package.Id}: sizeBytes fora do limite";
            if (!PackageReference.TryParse(package.Source, package.Ref, out _)) yield return $"{package.Id}: ref inválido para {package.Source}";
            if (package.Install.Count == 0) yield return $"{package.Id}: install vazio";
        }

        foreach (var operation in r.Prepare.Concat(r.Packages.SelectMany(p => p.Install)))
            if (ValidateOperation(operation) is { } problem) yield return problem;
    }

    private static string? ValidateOperation(RecipeOperation operation) => operation switch
    {
        CopyOperation c when c.From == SafeRelativePath.Root || c.To == SafeRelativePath.Root => "copy exige arquivo em from e to",
        // Copiar uma raiz inteira levaria junto dados de outros programas.
        BackupPathOperation b when b.Path == SafeRelativePath.Root => "backupPath não aceita a pasta raiz",
        WriteIniOperation i when !IsIniEntry(i.Section, i.Key, i.Value) => "writeIni com seção, chave ou valor inválido",
        WriteJsonOperation j when j.Path.Count == 0 || j.Path.Any(string.IsNullOrEmpty)
            || j.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False) => "writeJson exige path e valor simples",
        ConflictFileOperation c when string.IsNullOrWhiteSpace(c.Reason) => "conflictFile exige reason",
        _ => null,
    };

    internal static bool IsIniEntry(string section, string key, string value) =>
        IsSingleLine(section) && !section.Contains(']', StringComparison.Ordinal)
        && IsSingleLine(key) && key.Length > 0 && !key.Contains('=', StringComparison.Ordinal)
        && IsSingleLine(value);

    /// <summary>U+2028 e U+2029 não são controle, mas quebram linha na edição seguinte do arquivo.</summary>
    internal static bool IsSingleLine(string text) => !text.Any(c => char.IsControl(c) || c is '\u2028' or '\u2029');

    private static bool IsExe(SafeRelativePath path) => path.Value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*\\z")] private static partial Regex IdPattern();
    [GeneratedRegex("^BepInEx/config/[A-Za-z0-9._-]+\\.cfg\\z")] private static partial Regex ModConfigPattern();
    [GeneratedRegex("^[0-9]{1,20}\\z")] private static partial Regex BuildPattern();
    [GeneratedRegex("^[0-9a-f]{64}\\z")] private static partial Regex Sha256Pattern();

    private sealed class SafeRelativePathConverter : JsonConverter<SafeRelativePath>
    {
        public override SafeRelativePath Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            SafeRelativePath.Parse(reader.GetString() ?? throw new JsonException("caminho nulo"));

        public override void Write(Utf8JsonWriter writer, SafeRelativePath value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
