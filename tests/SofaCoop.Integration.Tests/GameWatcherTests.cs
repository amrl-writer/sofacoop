using SofaCoop.Platform.Steam;

namespace SofaCoop.Integration.Tests;

public class GameWatcherTests
{
    /// <summary>Cada letra é uma pergunta: A de aberto, qualquer outra de fechado. A última vale para sempre.</summary>
    private static Task<PlayEnd> Watch(string story, int earlyMs = 0)
    {
        var i = 0;
        return new GameWatcher(() => story[Math.Min(i++, story.Length - 1)] == 'A')
        {
            OpenTimeout = TimeSpan.FromMilliseconds(400),
            Poll = TimeSpan.FromMilliseconds(5),
            Early = TimeSpan.FromMilliseconds(earlyMs),
        }.WaitAsync();
    }

    [Fact]
    public async Task Jogo_que_nao_abre_tem_prazo() => Assert.Equal(PlayEnd.NeverOpened, await Watch("-"));

    [Fact]
    public async Task Termina_quando_o_jogo_fecha() => Assert.Equal(PlayEnd.Closed, await Watch("--AAAA-"));

    [Fact]
    public async Task Fechar_logo_depois_de_abrir_e_diferente() => Assert.Equal(PlayEnd.ClosedEarly, await Watch("-AA-", 60_000));

    [Fact]
    public async Task Jogo_que_reabre_pela_Steam_nao_conta_como_fechado()
    {
        var questions = 0;
        var end = await new GameWatcher(() => ++questions is < 3 or (> 8 and < 30))
        {
            OpenTimeout = TimeSpan.FromSeconds(30),
            Poll = TimeSpan.FromMilliseconds(5),
            // O jogo some por seis olhadas: uma a menos que o limite.
            MissesToClose = 7,
            Early = TimeSpan.Zero,
        }.WaitAsync();
        Assert.Equal(PlayEnd.Closed, end);
        Assert.True(questions > 30, $"parou de olhar cedo: {questions}");
    }
}
