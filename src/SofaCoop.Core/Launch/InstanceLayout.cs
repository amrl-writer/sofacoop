namespace SofaCoop.Core.Launch;

/// <summary>Retângulo em pixels da tela.</summary>
public readonly record struct ScreenArea(int X, int Y, int Width, int Height);

/// <summary>Divide a tela entre as cópias do jogo, sem sobra nem sobreposição.</summary>
public static class InstanceLayout
{
    public const int MaxInstances = 4;

    /// <summary>Dois lado a lado; três com o último embaixo, largo; quatro em grade.</summary>
    public static IReadOnlyList<ScreenArea> Split(ScreenArea screen, int players)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(players, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(players, MaxInstances);
        var (left, right) = (screen.Width / 2, screen.Width - (screen.Width / 2));
        var (top, bottom) = (screen.Height / 2, screen.Height - (screen.Height / 2));
        var (middleX, middleY) = (screen.X + left, screen.Y + top);
        return players switch
        {
            2 => [new(screen.X, screen.Y, left, screen.Height), new(middleX, screen.Y, right, screen.Height)],
            3 => [new(screen.X, screen.Y, left, top), new(middleX, screen.Y, right, top), new(screen.X, middleY, screen.Width, bottom)],
            _ => [new(screen.X, screen.Y, left, top), new(middleX, screen.Y, right, top), new(screen.X, middleY, left, bottom), new(middleX, middleY, right, bottom)],
        };
    }
}
