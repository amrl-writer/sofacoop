using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace SofaCoop.Core.Recipes;

/// <summary>
/// Referência a um pacote numa fonte conhecida. A receita nunca traz endereço livre:
/// o endereço é montado aqui, a partir de partes validadas.
/// </summary>
/// <param name="PageUri">Página do autor, para crédito.</param>
/// <param name="DownloadUri">Nulo quando a fonte não permite baixar direto, como o Nexus.</param>
public sealed partial record PackageReference(Uri PageUri, Uri? DownloadUri)
{
    public static bool TryParse(PackageSource source, string value, [NotNullWhen(true)] out PackageReference? reference)
    {
        reference = null;
        var parts = value.Split('/');
        if (parts.Any(p => !PartPattern().IsMatch(p) || p.Contains("..", StringComparison.Ordinal))) return false;

        reference = (source, parts) switch
        {
            (PackageSource.Thunderstore, [var owner, var name, var version]) => new(
                new Uri($"https://thunderstore.io/package/{owner}/{name}/"),
                new Uri($"https://thunderstore.io/package/download/{owner}/{name}/{version}/")),
            // Projeto sem lançamento: o código de um commit, que não muda.
            (PackageSource.GitHub, [var owner, var repo, "archive", var commit]) when CommitPattern().IsMatch(commit) => new(
                new Uri($"https://github.com/{owner}/{repo}"),
                new Uri($"https://github.com/{owner}/{repo}/archive/{commit}")),
            (PackageSource.GitHub, [var owner, var repo, var tag, var asset]) => new(
                new Uri($"https://github.com/{owner}/{repo}/releases/tag/{tag}"),
                new Uri($"https://github.com/{owner}/{repo}/releases/download/{tag}/{asset.Replace("+", "%2B", StringComparison.Ordinal)}")),
            (PackageSource.Nexus, [var game, var mod, var file]) when mod.All(char.IsAsciiDigit) && file.All(char.IsAsciiDigit) => new(
                new Uri($"https://www.nexusmods.com/{game}/mods/{mod}?tab=files&file_id={file}"),
                null),
            (PackageSource.Nexus, [var game, var mod]) when mod.All(char.IsAsciiDigit) => new(new Uri($"https://www.nexusmods.com/{game}/mods/{mod}?tab=files"), null),
            _ => null,
        };
        return reference is not null;
    }

    [GeneratedRegex("^[0-9a-f]{40}\\.zip\\z")] private static partial Regex CommitPattern();
    [GeneratedRegex("^[A-Za-z0-9_][A-Za-z0-9._+-]{0,99}\\z")] private static partial Regex PartPattern();
}
