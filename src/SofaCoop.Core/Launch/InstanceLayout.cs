using System.Globalization;

namespace SofaCoop.Core.Launch;

/// <summary>Retângulo em pixels da tela.</summary>
public readonly record struct ScreenArea(int X, int Y, int Width, int Height);

/// <summary>Como a pessoa quer a tela dividida. Com quatro só há a grade.</summary>
public enum SplitLayout
{
    /// <summary>Dois lado a lado; três com o último embaixo, largo.</summary>
    Standard,

    /// <summary>Dois um em cima do outro; três com o primeiro à esquerda, alto.</summary>
    Alternate,
}

/// <summary>Divide a tela entre as cópias do jogo, sem sobra nem sobreposição.</summary>
public static class InstanceLayout
{
    public const int MaxInstances = 4;

    /// <summary>O maior retângulo com esta proporção dentro do pedaço, no meio dele.</summary>
    public static ScreenArea Fit(ScreenArea area, string? aspect)
    {
        if (aspect?.Split(':') is not [var across, var down]) return area;
        var (x, y) = (int.Parse(across, CultureInfo.InvariantCulture), int.Parse(down, CultureInfo.InvariantCulture));
        var width = Math.Min(area.Width, area.Height * x / y);
        var height = Math.Min(area.Height, area.Width * y / x);
        return new(area.X + ((area.Width - width) / 2), area.Y + ((area.Height - height) / 2), width, height);
    }

    /// <summary>O jogador 1 fica sempre no canto de cima, à esquerda.</summary>
    public static IReadOnlyList<ScreenArea> Split(ScreenArea screen, int players, SplitLayout layout = SplitLayout.Standard)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(players, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(players, MaxInstances);
        var (left, right) = (screen.Width / 2, screen.Width - (screen.Width / 2));
        var (top, bottom) = (screen.Height / 2, screen.Height - (screen.Height / 2));
        var (middleX, middleY) = (screen.X + left, screen.Y + top);
        return (players, layout) switch
        {
            (2, SplitLayout.Alternate) => [new(screen.X, screen.Y, screen.Width, top), new(screen.X, middleY, screen.Width, bottom)],
            (3, SplitLayout.Alternate) => [new(screen.X, screen.Y, left, screen.Height), new(middleX, screen.Y, right, top), new(middleX, middleY, right, bottom)],
            (2, _) => [new(screen.X, screen.Y, left, screen.Height), new(middleX, screen.Y, right, screen.Height)],
            (3, _) => [new(screen.X, screen.Y, left, top), new(middleX, screen.Y, right, top), new(screen.X, middleY, screen.Width, bottom)],
            _ => [new(screen.X, screen.Y, left, top), new(middleX, screen.Y, right, top), new(screen.X, middleY, left, bottom), new(middleX, middleY, right, bottom)],
        };
    }
}
