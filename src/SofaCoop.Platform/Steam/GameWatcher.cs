using System.Diagnostics;

namespace SofaCoop.Platform.Steam;

public enum PlayEnd
{
    /// <summary>O jogo não apareceu no prazo: a Steam pode estar esperando uma resposta ou atualizando.</summary>
    NeverOpened,

    /// <summary>Abriu e fechou antes de dar tempo de jogar.</summary>
    ClosedEarly,
    Closed,
}

/// <summary>Acompanha um jogo que quem abre é a Steam, então não há processo filho para esperar.</summary>
public sealed class GameWatcher(Func<bool> isRunning)
{
    /// <summary>Inclui a Steam abrir, entrar na conta e conferir a nuvem.</summary>
    public TimeSpan OpenTimeout { get; init; } = TimeSpan.FromMinutes(3);

    public TimeSpan Poll { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Olhadas seguidas sem o jogo para dizer que fechou. Alguns fecham e abrem de novo pela Steam logo no começo.
    /// Conta olhadas e não tempo: com o computador travando, uma só poderia parecer muito tempo.
    /// </summary>
    public int MissesToClose { get; init; } = 6;

    public TimeSpan Early { get; init; } = TimeSpan.FromSeconds(30);

    public async Task<PlayEnd> WaitAsync()
    {
        var clock = Stopwatch.StartNew();
        while (!isRunning())
        {
            if (clock.Elapsed >= OpenTimeout) return PlayEnd.NeverOpened;
            await Task.Delay(Poll).ConfigureAwait(false);
        }

        var opened = clock.Elapsed;
        var lastSeen = opened;
        for (var misses = 0; misses < MissesToClose;)
        {
            await Task.Delay(Poll).ConfigureAwait(false);
            if (!isRunning()) misses++;
            else (misses, lastSeen) = (0, clock.Elapsed);
        }

        return lastSeen - opened < Early ? PlayEnd.ClosedEarly : PlayEnd.Closed;
    }
}
