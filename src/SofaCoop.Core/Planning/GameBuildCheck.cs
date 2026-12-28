using SofaCoop.Core.Recipes;

namespace SofaCoop.Core.Planning;

public enum BuildCompatibility
{
    /// <summary>A build atual foi testada por uma pessoa.</summary>
    Tested,

    /// <summary>A build mudou desde a instalação ou não está entre as testadas.</summary>
    Changed,

    /// <summary>Não há teste registrado ou não deu para ler a build.</summary>
    Unknown,
}

public static class GameBuildCheck
{
    public static BuildCompatibility Evaluate(Recipe recipe, string? currentBuild, string? buildAtInstall)
    {
        if (currentBuild is null) return BuildCompatibility.Unknown;
        if (recipe.TestedGameBuilds.Contains(currentBuild, StringComparer.Ordinal)) return BuildCompatibility.Tested;
        if (buildAtInstall is not null && buildAtInstall != currentBuild) return BuildCompatibility.Changed;
        return recipe.TestedGameBuilds.Count > 0 ? BuildCompatibility.Changed : BuildCompatibility.Unknown;
    }
}
