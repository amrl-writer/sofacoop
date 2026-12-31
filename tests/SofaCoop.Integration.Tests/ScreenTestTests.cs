using SofaCoop.Core;
using SofaCoop.Core.Launch;
using SofaCoop.Core.Recipes;
using SofaCoop.Platform.Steam;

namespace SofaCoop.Integration.Tests;

/// <summary>O teste automático contra um jogo de mentira, com telas de abertura e um menu.</summary>
public class ScreenTestTests
{
    private static readonly SelfTest Setup = new() { Wake = TestButton.A, Probe = [TestButton.Down, TestButton.Up] };

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Jogo_isolado_passa(int players) => Assert.Equal(SelfTestEnd.Passed, await RunAsync(new FakeGame(players)));

    [Fact]
    public async Task Controle_que_mexe_nas_duas_telas_reprova() => Assert.Equal(SelfTestEnd.Leaked, await RunAsync(new FakeGame(2) { Leaks = true }));

    /// <summary>"Aperte qualquer botão" muda com o botão do teste, mas não volta: ainda não é o menu.</summary>
    [Fact]
    public async Task Abertura_que_aceita_qualquer_botao_nao_engana()
    {
        var game = new FakeGame(2) { AnyButton = true };
        Assert.Equal(SelfTestEnd.Passed, await RunAsync(game));
        Assert.All(game.Screens, s => Assert.True(s.Intro == 0));
    }

    /// <summary>Como no Dark Souls III: o item escolhido acende e apaga sozinho.</summary>
    [Theory]
    [InlineData(false, SelfTestEnd.Passed)]
    [InlineData(true, SelfTestEnd.Leaked)]
    public async Task Item_que_pisca_nao_confunde(bool leaks, SelfTestEnd expected) => Assert.Equal(expected, await RunAsync(new FakeGame(2) { Pulses = true, Leaks = leaks }));

    /// <summary>
    /// Aconteceu no Dark Souls III: a abertura comeu o primeiro botão, o segundo deu a volta no menu e parou em "sair do jogo".
    /// </summary>
    [Fact]
    public async Task Botao_comido_pela_abertura_nao_leva_a_sair_do_jogo()
    {
        var game = new FakeGame(2) { AnyButton = true, QuitsAbove = true, Intro = 1 };
        Assert.Equal(SelfTestEnd.Passed, await RunAsync(game));
    }

    [Fact]
    public async Task Jogo_que_nao_responde_nao_e_aprovado() => Assert.Equal(SelfTestEnd.Unclear, await RunAsync(new FakeGame(2) { Deaf = true }));

    [Fact]
    public async Task Sem_imagem_nao_e_aprovado() => Assert.Equal(SelfTestEnd.Unclear, await RunAsync(new FakeGame(2) { Hidden = true }));

    [Fact]
    public async Task Jogo_que_fecha_no_meio_vira_erro()
    {
        var game = new FakeGame(2) { ClosesAfter = 30 };
        await Assert.ThrowsAsync<LaunchException>(() => RunAsync(game));
    }

    [Fact]
    public void Foto_reduzida_e_a_media_de_cada_bloco()
    {
        // Metade de cima branca, metade de baixo preta, num tamanho que não divide certo.
        const int width = 163, height = 95;
        var pixels = new byte[width * height * 4];
        pixels.AsSpan(0, width * (47 * height / 95) * 4).Fill(255);
        var small = WindowCamera.Shrink(pixels, width, height);
        Assert.Equal(WindowCamera.Width * WindowCamera.Height, small.Length);
        Assert.All(small.Take(WindowCamera.Width * 22), p => Assert.Equal(255, p));
        Assert.All(small.Skip(WindowCamera.Width * 23), p => Assert.Equal(0, p));
    }

    [Fact]
    public async Task Janela_que_nao_existe_nao_tem_foto() => Assert.Null(await WindowCamera.LookAsync(0));

    private static async Task<SelfTestEnd> RunAsync(FakeGame game)
    {
        var pads = new SimulatedPads(game.Screens.Count);
        return await new ScreenTest(Setup, game.Screens.Count, pads, i => Task.FromResult(game.Look(i)), _ =>
        {
            game.Read(pads.Read());
            return Task.CompletedTask;
        }, _ => { }).RunAsync();
    }

    private sealed class FakeScreen
    {
        public int Intro { get; set; } = 3;
        public int Line { get; set; }
        public PadButtons Held { get; set; }
    }

    private sealed class FakeGame(int players)
    {
        private int _looks;

        public IReadOnlyList<FakeScreen> Screens { get; } = [.. Enumerable.Range(0, players).Select(_ => new FakeScreen())];
        public bool Leaks { get; init; }
        public bool AnyButton { get; init; }
        public bool Pulses { get; init; }
        /// <summary>O item acima do primeiro, dando a volta, é "sair do jogo".</summary>
        public bool QuitsAbove { get; init; }
        public int Intro { init => Screens.ToList().ForEach(s => s.Intro = value); }
        public bool Deaf { get; init; }
        public bool Hidden { get; init; }
        public int ClosesAfter { get; init; } = int.MaxValue;

        public void Read(IReadOnlyList<PadState> pads)
        {
            for (var i = 0; i < Screens.Count; i++)
            {
                var (screen, now) = (Screens[i], Leaks ? pads.Aggregate(PadButtons.None, (all, p) => all | p.Buttons) : pads[i].Buttons);
                var pressed = now & ~screen.Held;
                screen.Held = now;
                if (Deaf || pressed == PadButtons.None) continue;
                if (screen.Intro > 0)
                {
                    if (AnyButton || pressed.HasFlag(PadButtons.A)) screen.Intro--;
                }
                else if (QuitsAbove && screen.Line == 2 && pressed.HasFlag(PadButtons.A)) throw new LaunchException(LaunchFailure.CopyClosed);
                else if (QuitsAbove && pressed.HasFlag(PadButtons.Down)) screen.Line = (screen.Line + 1) % 3;
                else if (QuitsAbove && pressed.HasFlag(PadButtons.Up)) screen.Line = (screen.Line + 2) % 3;
                else if (pressed.HasFlag(PadButtons.Down)) screen.Line = 1;
                else if (pressed.HasFlag(PadButtons.Up)) screen.Line = 0;
            }
        }

        public byte[]? Look(int player)
        {
            if (++_looks > ClosesAfter) throw new LaunchException(LaunchFailure.CopyClosed);
            if (Hidden) return null;
            var image = new byte[WindowCamera.Width * WindowCamera.Height];
            var screen = Screens[player];
            image.AsSpan((screen.Intro > 0 ? 10 + screen.Intro : screen.Line) * WindowCamera.Width, 40).Fill(Pulses ? (byte)(20 + (180 * Math.Abs((_looks / players % 14) - 7) / 7)) : (byte)200);
            return image;
        }
    }
}
