namespace SofaCoop.Core.Launch;

public enum ModHealth
{
    /// <summary>Não há registro que diga.</summary>
    Unknown,
    Loaded,

    /// <summary>O jogo abriu e o carregador de mods não rodou.</summary>
    NotLoaded,

    /// <summary>O mod procurou no jogo uma peça que não existe mais: quase sempre, atualização do jogo.</summary>
    Broken,
}

/// <summary>Entende o registro do BepInEx e do MelonLoader sem saber qual é o mod.</summary>
public static class ModLog
{
    private static readonly string[] Signs =
    [
        "TypeLoadException", "MissingMethodException", "MissingFieldException", "MissingMemberException", "HarmonyException",
        // Do BepInEx: "Could not load [Mod] because it has missing dependencies" e "Error loading [Mod]". Do MelonLoader: "Failed to load Melon".
        "Could not load [", "Error loading [", "Failed to load Melon", "could not hook the game", "Turned itself off",
    ];

    /// <summary>Linha que mostra que o mod não combinou com o jogo.</summary>
    public static bool IsProblem(string line) =>
        // Jogos em Unity geram este sozinhos, ao listar as próprias peças.
        !line.Contains("ReflectionTypeLoadException", StringComparison.Ordinal) && Signs.Any(s => line.Contains(s, StringComparison.Ordinal));

    public static ModHealth Check(IEnumerable<string> lines) => lines.Any(IsProblem) ? ModHealth.Broken : ModHealth.Loaded;
}
