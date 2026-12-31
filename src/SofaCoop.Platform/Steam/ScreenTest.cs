using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;

namespace SofaCoop.Platform.Steam;

/// <summary>Controles que só o teste aperta. Os de verdade não chegam às cópias enquanto ele roda.</summary>
internal sealed class SimulatedPads(int players)
{
    private volatile IReadOnlyList<PadState> _now = Rest(players);

    public IReadOnlyList<PadState> Read() => _now;

    public void Hold(IReadOnlyCollection<int> who, PadButtons buttons) => _now = [.. Rest(players).Select(p => who.Contains(p.Slot) ? p with { Buttons = buttons } : p)];

    public void Release() => _now = Rest(players);

    private static List<PadState> Rest(int players) => [.. Enumerable.Range(0, players).Select(i => new PadState(i, PadButtons.None, 0, 0) { Id = $"teste {i}" })];
}

/// <summary>Aperta os botões da receita num controle por vez e olha todas as telas (ADR 0020).</summary>
/// <param name="log">Só números e botões, para o diagnóstico.</param>
/// <param name="look">A imagem reduzida da tela de um jogador, ou nulo se não deu para ver.</param>
internal sealed class ScreenTest(SelfTest setup, int players, SimulatedPads pads, Func<int, Task<byte[]?>> look, Func<TimeSpan, Task> wait, Action<string> log)
{
    private const int MaxWakes = 20;
    private const int Rounds = 3;
    private const int Samples = 16;
    private static readonly TimeSpan BetweenSamples = TimeSpan.FromMilliseconds(125);
    private static readonly TimeSpan Press = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan Loading = TimeSpan.FromSeconds(2);

    public async Task<SelfTestEnd> RunAsync()
    {
        if (!await ReachMenuAsync().ConfigureAwait(false)) return SelfTestEnd.Unclear;
        var presses = new List<TestPress>();
        // Entre o fim de um aperto e o começo do outro ninguém mexe: a diferença é o que a tela muda sozinha.
        var still = await WatchAsync().ConfigureAwait(false);
        for (var round = 0; round < Rounds; round++)
        {
            for (var player = 0; player < players; player++)
            {
                foreach (var button in setup.Probe)
                {
                    var before = await WatchAsync().ConfigureAwait(false);
                    await TapAsync([player], button).ConfigureAwait(false);
                    var after = await WatchAsync().ConfigureAwait(false);
                    if (still is null || before is null || after is null)
                    {
                        log("teste: sem imagem de uma das telas");
                        return SelfTestEnd.Unclear;
                    }

                    presses.Add(new TestPress(player, Compare(still, before), Compare(before, after)));
                    still = after;
                    log($"teste: controle {player + 1} {button}, parada {string.Join(' ', presses[^1].Idle)}, mudou {string.Join(' ', presses[^1].Changed)}");
                }
            }
        }

        return ScreenJudge.Judge(presses, players);
    }

    /// <summary>
    /// Passa a abertura até cada tela responder ao primeiro botão e voltar com o segundo. Tela que só avança não serve.
    /// Aqui todos apertam juntos: quem mexe em qual tela só é medido depois.
    /// </summary>
    private async Task<bool> ReachMenuAsync()
    {
        var waiting = Enumerable.Range(0, players).ToList();
        for (var wakes = 0; wakes < MaxWakes; wakes++)
        {
            var before = await WatchAsync().ConfigureAwait(false);
            await TapAsync(waiting, setup.Probe[0]).ConfigureAwait(false);
            var changed = await WatchAsync().ConfigureAwait(false);
            await TapAsync(waiting, setup.Probe[1]).ConfigureAwait(false);
            var back = await WatchAsync().ConfigureAwait(false);
            var still = new List<int>();
            if (before is not null && changed is not null && back is not null)
            {
                still = waiting.FindAll(p => ScreenJudge.Difference(before[p], back[p]) < ScreenJudge.Moved);
                waiting.RemoveAll(p => still.Contains(p) && ScreenJudge.Difference(before[p], changed[p]) >= ScreenJudge.Moved);
            }

            if (waiting.Count == 0)
            {
                log($"teste: menu depois de {wakes} voltas");
                return true;
            }

            // Tela que ainda está mudando pode ter perdido um dos dois botões. Confirmar ali escolheria um item qualquer, até "sair do jogo".
            // Fundo que nunca para também muda: a cada poucas voltas confirma assim mesmo.
            await TapAsync(waiting.FindAll(p => still.Contains(p) || wakes % 4 == 3), setup.Wake!.Value).ConfigureAwait(false);
            await wait(Loading).ConfigureAwait(false);
        }

        log($"teste: sem menu em {string.Join(' ', waiting.Select(p => p + 1))}");
        return false;
    }

    private async Task TapAsync(IReadOnlyCollection<int> who, TestButton button)
    {
        pads.Hold(who, (PadButtons)button);
        await wait(Press).ConfigureAwait(false);
        pads.Release();
        await wait(Settle).ConfigureAwait(false);
    }

    /// <summary>
    /// O tom mais claro de cada ponto durante um tempo. O item escolhido de um menu costuma acender e apagar:
    /// numa foto só, isso pareceria alguém mexendo.
    /// </summary>
    private async Task<byte[][]?> WatchAsync()
    {
        var all = new byte[players][];
        for (var sample = 0; sample < Samples; sample++)
        {
            for (var i = 0; i < players; i++)
            {
                if (await look(i).ConfigureAwait(false) is not { } screen) return null;
                all[i] = all[i] is { } brightest ? [.. brightest.Zip(screen, Math.Max)] : screen;
            }

            await wait(BetweenSamples).ConfigureAwait(false);
        }

        return all;
    }

    private static List<int> Compare(byte[][] before, byte[][] after) => [.. before.Zip(after, (b, a) => ScreenJudge.Difference(b, a))];
}
