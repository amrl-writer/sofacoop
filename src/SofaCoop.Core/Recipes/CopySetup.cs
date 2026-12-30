using System.Text.RegularExpressions;
using SofaCoop.Core.Launch;

namespace SofaCoop.Core.Recipes;

/// <summary>
/// Cada jogador abre o jogo de uma pasta própria, e tem saves e configuração próprios. A pasta da Steam não muda (ADR 0019).
/// Os pacotes são instalados nessas pastas.
/// </summary>
public sealed partial record CopySetup
{
    /// <summary>O iniciador do mod, que abre o jogo e fecha. Sem ele, abre o executável do jogo.</summary>
    public SafeRelativePath? Launcher { get; init; }

    /// <summary>Travas com que o jogo recusa a segunda cópia.</summary>
    public IReadOnlyList<string> Locks { get; init; } = [];

    /// <summary>Proporção da imagem, como "16:9". A janela cabe no pedaço da pessoa sem esticar. Sem ela, ocupa o pedaço inteiro.</summary>
    public string? Aspect { get; init; }

    /// <summary>O jogo pede um nome digitado: quem usa controle segura os dois analógicos, e o SofaCoop escreve.</summary>
    public bool TypesName { get; init; }

    /// <summary>Valores que mudam a cada partida ou de pessoa para pessoa.</summary>
    public IReadOnlyList<CopyIni> Ini { get; init; } = [];

    /// <summary>Arquivos de configuração inteiros, na pasta de usuário de cada um.</summary>
    public IReadOnlyList<CopyFile> Files { get; init; } = [];

    internal IEnumerable<string> FindProblems()
    {
        if (Launcher is not null && !Launcher.Value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) yield return "copies.launcher deve ser um .exe";
        if (Locks.Any(l => !LockPattern().IsMatch(l))) yield return "copies.locks com nome inválido";
        if (Aspect is not null && !AspectPattern().IsMatch(Aspect)) yield return "copies.aspect deve ser como 16:9";
        // Só configuração: nada que o Windows ou o jogo execute.
        if (Ini.Select(i => i.File).Concat(Files.Select(f => f.Path)).Any(p => !ConfigPattern().IsMatch(p.Value))) yield return "copies só escreve em .ini, .cfg, .txt, .xml e .json";
        if (Ini.Any(i => !RecipeReader.IsIniEntry(i.Section, i.Key, i.Value) || !InstanceArguments.IsValidText(i.Value))) yield return "copies.ini com seção, chave ou valor inválido";
        if (Files.Any(f => f.Lines.Count == 0 || f.Lines.Any(l => !RecipeReader.IsSingleLine(l) || !InstanceArguments.IsValidText(l)))) yield return "copies.files com linha inválida";
        if (Files.Any(f => f.Root is not (BackupRoot.RoamingAppData or BackupRoot.LocalAppData))) yield return "copies.files só vale para roamingAppData e localAppData";
    }

    [GeneratedRegex("^[A-Za-z0-9_.-]{3,64}\\z")] private static partial Regex LockPattern();
    [GeneratedRegex("^[1-9][0-9]?:[1-9][0-9]?\\z")] private static partial Regex AspectPattern();
    [GeneratedRegex("\\.(ini|cfg|txt|xml|json)\\z", RegexOptions.IgnoreCase)] private static partial Regex ConfigPattern();
}

/// <param name="Value">Aceita os campos de <see cref="InstanceArguments.IsValidText"/>.</param>
public sealed record CopyIni(SafeRelativePath File, string Section, string Key, string Value);

/// <param name="Utf16">O jogo só lê o arquivo nessa codificação.</param>
public sealed record CopyFile(BackupRoot Root, SafeRelativePath Path, IReadOnlyList<string> Lines, bool Utf16 = false);
