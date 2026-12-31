using System.Text.Json.Serialization;
using SofaCoop.Core.Launch;

namespace SofaCoop.Core.Recipes;

/// <summary>
/// Como o launcher testa o coop sozinho, neste computador, antes da primeira partida (ADR 0020).
/// Com uma cópia por pessoa, ele aperta botões e compara as telas. Com o mod dentro do jogo, usa o teste que o próprio mod traz.
/// </summary>
public sealed record SelfTest
{
    /// <summary>Botão que passa as telas de abertura. Só para <see cref="LaunchKind.MultiInstance"/>.</summary>
    public TestButton? Wake { get; init; }

    /// <summary>Dois botões: o primeiro muda a tela, o segundo desfaz. Só para <see cref="LaunchKind.MultiInstance"/>.</summary>
    public IReadOnlyList<TestButton> Probe { get; init; } = [];

    /// <summary>O que pede ao mod para se testar e fechar o jogo. Só para <see cref="LaunchKind.Steam"/>.</summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>Textos que precisam aparecer, todos, no registro do mod.</summary>
    public IReadOnlyList<string> Expect { get; init; } = [];

    internal IEnumerable<string> FindProblems(LaunchKind kind)
    {
        var screens = Wake is not null || Probe.Count > 0;
        var mod = Arguments.Count > 0 || Expect.Count > 0;
        if (kind == LaunchKind.MultiInstance ? mod || Wake is null || Probe.Count != 2 || Probe[0] == Probe[1] : screens || kind != LaunchKind.Steam || Arguments.Count == 0 || Expect.Count == 0)
            yield return "selfTest exige wake e dois botões diferentes em probe no multiInstance, ou arguments e expect no steam";
        // Nada de campos: o teste não sabe quem joga nem onde.
        if (Arguments.Count > 20 || Arguments.Any(a => !InstanceArguments.IsValid(a) || a.Contains('{', StringComparison.Ordinal))) yield return "selfTest.arguments inválido";
        if (Expect.Count > 20 || Expect.Any(e => string.IsNullOrWhiteSpace(e) || e.Length > 200 || !RecipeReader.IsSingleLine(e))) yield return "selfTest.expect inválido";
    }
}

/// <summary>Só botões de menu.</summary>
public enum TestButton
{
    [JsonStringEnumMemberName("up")] Up = PadButtons.Up,
    [JsonStringEnumMemberName("down")] Down = PadButtons.Down,
    [JsonStringEnumMemberName("left")] Left = PadButtons.Left,
    [JsonStringEnumMemberName("right")] Right = PadButtons.Right,
    [JsonStringEnumMemberName("start")] Start = PadButtons.Start,
    [JsonStringEnumMemberName("a")] A = PadButtons.A,
    [JsonStringEnumMemberName("b")] B = PadButtons.B,
}
