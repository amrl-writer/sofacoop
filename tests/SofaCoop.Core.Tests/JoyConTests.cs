using SofaCoop.Core.JoyCons;

namespace SofaCoop.Core.Tests;

public class JoyConTests
{
    private const JoyConButtons Single = JoyConButtons.Sl | JoyConButtons.Sr;

    [Fact]
    public void Anuncio_do_Joy_Con_2_diz_o_lado_e_se_o_SYNC_foi_apertado()
    {
        // Exemplos da documentação, com os códigos do Joy-Con no lugar dos do Pro Controller.
        var sync = Convert.FromHexString("0100037E0567200001000000000000000F00000000000000");
        Assert.True(JoyCon2Protocol.TryReadAdvertisement(sync, out var side, out var pairing));
        Assert.Equal((JoyConSide.Left, true), (side, pairing));
        var back = Convert.FromHexString("0100037E0566200001005F1185EBF1480F00000000000000");
        Assert.True(JoyCon2Protocol.TryReadAdvertisement(back, out side, out pairing));
        Assert.Equal((JoyConSide.Right, false), (side, pairing));

        back[5] = 0x69; // Pro Controller 2
        Assert.False(JoyCon2Protocol.TryReadAdvertisement(back, out _, out _));
        Assert.False(JoyCon2Protocol.TryReadAdvertisement(sync.AsSpan(0, 15), out _, out _));
        Assert.False(JoyCon2Protocol.TryReadAdvertisement(new byte[24], out _, out _));
    }

    [Theory]
    [InlineData(JoyConSide.Left, 0, 0x01, JoyConButtons.None)]
    [InlineData(JoyConSide.Left, 2, 0x01, JoyConButtons.Down)]
    [InlineData(JoyConSide.Left, 2, 0x02, JoyConButtons.Up)]
    [InlineData(JoyConSide.Left, 2, 0x04, JoyConButtons.Right)]
    [InlineData(JoyConSide.Left, 2, 0x08, JoyConButtons.Left)]
    [InlineData(JoyConSide.Left, 2, 0x30, Single)]
    [InlineData(JoyConSide.Left, 2, 0x40, JoyConButtons.Shoulder)]
    [InlineData(JoyConSide.Left, 2, 0x80, JoyConButtons.Trigger)]
    [InlineData(JoyConSide.Left, 1, 0x29, JoyConButtons.Menu | JoyConButtons.Stick | JoyConButtons.System)]
    [InlineData(JoyConSide.Right, 2, 0xFF, JoyConButtons.None)]
    [InlineData(JoyConSide.Right, 0, 0x01, JoyConButtons.Y)]
    [InlineData(JoyConSide.Right, 0, 0x02, JoyConButtons.X)]
    [InlineData(JoyConSide.Right, 0, 0x04, JoyConButtons.B)]
    [InlineData(JoyConSide.Right, 0, 0x08, JoyConButtons.A)]
    [InlineData(JoyConSide.Right, 0, 0x30, Single)]
    [InlineData(JoyConSide.Right, 0, 0xC0, JoyConButtons.Shoulder | JoyConButtons.Trigger)]
    [InlineData(JoyConSide.Right, 1, 0x16, JoyConButtons.Menu | JoyConButtons.Stick | JoyConButtons.System)]
    public void Botoes_do_Joy_Con_2(JoyConSide side, int at, byte bits, JoyConButtons expected)
    {
        var report = new byte[63];
        report[4 + at] = bits;
        Assert.True(JoyCon2Protocol.TryReadReport(side, report, new StickScale(), out var state));
        Assert.Equal(expected, state.Buttons);
        Assert.False(JoyCon2Protocol.TryReadReport(side, report.AsSpan(0, 15), new StickScale(), out _));
    }

    [Theory]
    [InlineData(JoyConSide.Left, 5, 0x01, JoyConButtons.Down)]
    [InlineData(JoyConSide.Left, 5, 0x02, JoyConButtons.Up)]
    [InlineData(JoyConSide.Left, 5, 0x04, JoyConButtons.Right)]
    [InlineData(JoyConSide.Left, 5, 0x08, JoyConButtons.Left)]
    [InlineData(JoyConSide.Left, 5, 0x30, Single)]
    [InlineData(JoyConSide.Left, 5, 0xC0, JoyConButtons.Shoulder | JoyConButtons.Trigger)]
    [InlineData(JoyConSide.Left, 4, 0x29, JoyConButtons.Menu | JoyConButtons.Stick | JoyConButtons.System)]
    [InlineData(JoyConSide.Right, 3, 0x01, JoyConButtons.Y)]
    [InlineData(JoyConSide.Right, 3, 0x02, JoyConButtons.X)]
    [InlineData(JoyConSide.Right, 3, 0x04, JoyConButtons.B)]
    [InlineData(JoyConSide.Right, 3, 0x08, JoyConButtons.A)]
    [InlineData(JoyConSide.Right, 4, 0x16, JoyConButtons.Menu | JoyConButtons.Stick | JoyConButtons.System)]
    public void Botoes_do_Joy_Con_1(JoyConSide side, int at, byte bits, JoyConButtons expected)
    {
        var report = new byte[49];
        report[0] = 0x30;
        report[at] = bits;
        Assert.True(JoyCon1Protocol.TryReadReport(side, report, new StickScale(), out var state));
        Assert.Equal(expected, state.Buttons);
        report[0] = 0x3F;
        Assert.False(JoyCon1Protocol.TryReadReport(side, report, new StickScale(), out _));
    }

    [Fact]
    public void Comandos_seguem_a_documentacao()
    {
        Assert.Equal("09910107000800000200000000000000", Convert.ToHexString(JoyCon2Protocol.Lights(1)));
        Assert.Equal(["0C9101020004000003000000", "0C9101040004000003000000", "0A9101020004000003000000"], JoyCon2Protocol.Greeting.Select(Convert.ToHexString));
        Assert.StartsWith("0105000140400001404003300000", Convert.ToHexString(JoyCon1Protocol.FullMode(0x15)));
        Assert.StartsWith("0102000140400001404030080000", Convert.ToHexString(JoyCon1Protocol.Lights(2, 3)));
        Assert.Equal(49, JoyCon1Protocol.FullMode(0).Length);
        Assert.True(JoyCon1Protocol.TryIdentify(0x057E, 0x2006, out var side) && side == JoyConSide.Left);
        Assert.True(JoyCon1Protocol.TryIdentify(0x057E, 0x2007, out side) && side == JoyConSide.Right);
        Assert.False(JoyCon1Protocol.TryIdentify(0x057E, 0x2009, out _));
        Assert.False(JoyCon1Protocol.TryIdentify(0x054C, 0x2006, out _));
        Assert.True(JoyCon1Protocol.IsName("Joy-Con (L)"));
        Assert.False(JoyCon1Protocol.IsName("Pro Controller"));
    }

    [Fact]
    public void Alavanca_descansa_no_zero_e_chega_na_borda()
    {
        var stick = new StickScale();
        Assert.Equal((0, 0), stick.Read(Pack(0, 0)));
        Assert.Equal((0, 0), stick.Read(Pack(1950, 2080)));
        Assert.Equal((0, 0), stick.Read(Pack(2000, 2040)));
        var (x, y) = stick.Read(Pack(1950 + 1250, 2080));
        Assert.Equal((1, 0), (Math.Round(x, 6), Math.Round(y, 6)));
        Assert.Equal(-1, stick.Read(Pack(1950, 2080 - 1200)).Y, 6);
        // Depois de aprender o curso inteiro, a metade é a metade.
        Assert.InRange(stick.Read(Pack(1950 + 625, 2080)).X, 0.40, 0.50);
        // Na diagonal, não passa da borda.
        (x, y) = stick.Read(Pack(1950 + 1250, 2080 + 1250));
        Assert.True((x * x) + (y * y) <= 1.0001);
    }

    [Fact]
    public void Conectar_segurando_a_alavanca_nao_estraga_o_meio()
    {
        var stick = new StickScale();
        Assert.Equal(1, stick.Read(Pack(3200, 2000)).X, 6);
        Assert.Equal((0, 0), stick.Read(Pack(2010, 1990)));
    }

    [Fact]
    public void Par_vira_controle_de_Xbox_pela_posicao_dos_botoes()
    {
        var all = JoyConMapper.Pair(
            new(JoyConButtons.Up | JoyConButtons.Shoulder | JoyConButtons.Trigger | JoyConButtons.Menu | JoyConButtons.Stick, 0.5, -0.5),
            new(JoyConButtons.B | JoyConButtons.Menu | JoyConButtons.System, -1, 1));
        Assert.Equal(new GamepadState(PadButtons.Up | PadButtons.LeftShoulder | PadButtons.Back | PadButtons.LeftThumb | PadButtons.A | PadButtons.Start | PadButtons.Guide, true, false, 0.5, -0.5, -1, 1), all);
        Assert.Equal(PadButtons.B, JoyConMapper.Pair(default, new(JoyConButtons.A, 0, 0)).Buttons);
        Assert.Equal(PadButtons.X, JoyConMapper.Pair(default, new(JoyConButtons.Y, 0, 0)).Buttons);
        Assert.Equal(PadButtons.Y, JoyConMapper.Pair(default, new(JoyConButtons.X, 0, 0)).Buttons);
    }

    [Theory]
    // Deitado, o trilho fica para cima: o esquerdo gira para a esquerda e o direito para a direita.
    [InlineData(JoyConSide.Left, JoyConButtons.Left, PadButtons.A, 1, 0, 0, 1)]
    [InlineData(JoyConSide.Left, JoyConButtons.Down, PadButtons.B, 0, 1, -1, 0)]
    [InlineData(JoyConSide.Left, JoyConButtons.Up, PadButtons.X, -1, 0, 0, -1)]
    [InlineData(JoyConSide.Left, JoyConButtons.Right, PadButtons.Y, 0, -1, 1, 0)]
    [InlineData(JoyConSide.Right, JoyConButtons.A, PadButtons.A, -1, 0, 0, 1)]
    [InlineData(JoyConSide.Right, JoyConButtons.X, PadButtons.B, 0, 1, 1, 0)]
    [InlineData(JoyConSide.Right, JoyConButtons.B, PadButtons.X, 1, 0, 0, -1)]
    [InlineData(JoyConSide.Right, JoyConButtons.Y, PadButtons.Y, 0, -1, -1, 0)]
    public void Um_so_deitado_gira_botoes_e_alavanca(JoyConSide side, JoyConButtons button, PadButtons expected, double x, double y, double outX, double outY)
    {
        var output = JoyConMapper.Sideways(side, new(button | JoyConButtons.Sl, x, y));
        Assert.Equal((expected | PadButtons.LeftShoulder, outX, outY), (output.Buttons, output.LeftX, output.LeftY));
    }

    [Fact]
    public void L_e_R_juntos_formam_um_par()
    {
        var room = new Room();
        var (left, right) = (room.Connect("l", JoyConSide.Left), room.Connect("r", JoyConSide.Right));
        Assert.Equal([JoyConSide.Left, JoyConSide.Right], room.Hub.Status.Waiting);
        room.Move(left, JoyConButtons.Shoulder);
        Assert.Empty(room.Pads);
        room.Move(right, JoyConButtons.Trigger);
        var pad = Assert.Single(room.Pads);
        Assert.Equal(new JoyConPlayer(0, true, JoyConSide.Left, false), Assert.Single(room.Hub.Status.Players));

        // Os botões da escolha não chegam ao jogo.
        room.Move(left, JoyConButtons.None);
        Assert.Empty(pad.Sent);
        room.Move(right, JoyConButtons.None);
        room.Move(right, JoyConButtons.B);
        Assert.Equal([PadButtons.None, PadButtons.A], pad.Sent.Select(s => s.Buttons));
        // Repetir o mesmo estado não manda de novo.
        room.Move(right, JoyConButtons.B);
        Assert.Equal(2, pad.Sent.Count);
        Assert.Equal((0, 0), (left.Player, right.Player));
        Assert.Equal(["l", "r"], room.Remembered);
    }

    [Fact]
    public void SL_e_SR_usam_um_so_e_cabem_quatro_pessoas()
    {
        var room = new Room();
        var all = Enumerable.Range(0, 5).Select(i => room.Connect($"j{i}", i % 2 == 0 ? JoyConSide.Left : JoyConSide.Right)).ToList();
        foreach (var one in all) room.Move(one, Single);
        Assert.Equal(4, room.Pads.Count);
        Assert.Equal(JoyConSide.Left, Assert.Single(room.Hub.Status.Waiting));
        Assert.All(room.Hub.Status.Players, p => Assert.False(p.Pair));
        foreach (var one in all) room.Move(one, JoyConButtons.None);
        Assert.Equal([0, 1, 2, 3, null], all.Select(j => j.Player));
        room.Move(all[1], JoyConButtons.A);
        Assert.Equal(PadButtons.A, room.Pads[1].Sent[^1].Buttons);
        Assert.Equal(PadButtons.None, room.Pads[0].Sent[^1].Buttons);
    }

    [Fact]
    public void Quem_cai_solta_os_botoes_e_volta_para_o_mesmo_lugar()
    {
        var room = new Room();
        var (left, right) = (room.Connect("l", JoyConSide.Left), room.Connect("r", JoyConSide.Right));
        room.Move(left, JoyConButtons.Shoulder);
        room.Move(right, JoyConButtons.Shoulder);
        room.Move(left, JoyConButtons.None);
        room.Move(right, JoyConButtons.None);
        room.Source.Move(left, new JoyConState(JoyConButtons.Up, 1, 0));
        room.Hub.InFront = false;
        Assert.Empty(room.Source.Known);

        room.Source.Leave(left);
        var pad = Assert.Single(room.Pads);
        Assert.Equal(default, pad.Sent[^1]);
        Assert.False(pad.Disposed);
        Assert.True(Assert.Single(room.Hub.Status.Players).Missing);
        // No meio do jogo, procura só quem caiu.
        Assert.Equal(["l"], room.Source.Known);

        var again = room.Connect("l", JoyConSide.Left);
        // O aviso atrasado da conexão velha não derruba a nova.
        room.Source.Leave(left);
        room.Move(again, JoyConButtons.Down);
        Assert.Equal(PadButtons.Down, pad.Sent[^1].Buttons);
        Assert.Equal(0, again.Player);
        Assert.False(Assert.Single(room.Hub.Status.Players).Missing);
        Assert.Single(room.Pads);
        Assert.Empty(room.Source.Known);
    }

    [Fact]
    public void Procura_novos_so_com_a_tela_aberta_e_conhecidos_com_o_launcher_na_frente()
    {
        var room = new Room(known: ["l"]);
        Assert.Equal((false, "l"), (room.Source.NewOnes, string.Join(",", room.Source.Known)));
        room.Hub.Searching = true;
        Assert.True(room.Source.NewOnes);
        room.Hub.Searching = false;
        room.Hub.InFront = false;
        Assert.Equal((false, 0), (room.Source.NewOnes, room.Source.Known.Count));
    }

    [Fact]
    public void Sem_o_componente_nao_procura_e_instalar_basta()
    {
        var room = new Room(known: ["l"], installed: false);
        room.Hub.Searching = true;
        Assert.Equal((false, 0, false), (room.Source.NewOnes, room.Source.Known.Count, room.Hub.Status.Ready));
        room.Installed = true;
        room.Hub.Tick();
        Assert.True(room.Source.NewOnes);
        Assert.Single(room.Source.Known);
    }

    [Fact]
    public void Trocar_jogadores_solta_todos()
    {
        var room = new Room();
        var one = room.Connect("l", JoyConSide.Left);
        room.Move(one, Single);
        room.Hub.Regroup();
        Assert.True(room.Pads[0].Disposed);
        Assert.Empty(room.Hub.Status.Players);
        Assert.Single(room.Hub.Status.Waiting);
    }

    [Fact]
    public void Controle_que_demora_recebe_o_estado_depois_e_o_que_some_libera_o_lugar()
    {
        var room = new Room { NotYet = true };
        var one = room.Connect("l", JoyConSide.Left);
        room.Move(one, Single);
        room.Move(one, JoyConButtons.None);
        var pad = room.Pads[0];
        Assert.Empty(pad.Sent);
        Assert.Null(one.Player);
        room.NotYet = false;
        room.Move(one, JoyConButtons.None);
        Assert.Single(pad.Sent);

        pad.Broken = true;
        room.Move(one, JoyConButtons.Up);
        Assert.True(pad.Disposed);
        Assert.Empty(room.Hub.Status.Players);
        // Se o Windows recusa, a pessoa pode tentar de novo.
        room.Refuse = true;
        room.Move(one, Single);
        Assert.Empty(room.Hub.Status.Players);
        room.Refuse = false;
        room.Move(one, Single);
        Assert.Single(room.Hub.Status.Players);
    }

    [Fact]
    public void Soltar_recusado_e_repetido_ate_passar()
    {
        var room = new Room();
        var one = room.Connect("l", JoyConSide.Left);
        room.Move(one, Single);
        room.Move(one, JoyConButtons.None);
        room.Move(one, JoyConButtons.Left);
        var pad = room.Pads[0];
        Assert.Equal(PadButtons.A, pad.Sent[^1].Buttons);
        room.NotYet = true;
        room.Source.Leave(one);
        Assert.Equal(PadButtons.A, pad.Sent[^1].Buttons);
        room.NotYet = false;
        room.Hub.Tick();
        Assert.Equal(default, pad.Sent[^1]);
    }

    [Fact]
    public async Task Pareamento_velho_aparece_e_pode_ser_desfeito()
    {
        var room = new Room();
        room.Source.Stale = true;
        Assert.True(room.Hub.Status.Stale);
        await room.Hub.ForgetStaleAsync();
        Assert.False(room.Hub.Status.Stale);
    }

    [Fact]
    public void Conectar_com_a_alavanca_torta_se_corrige_quando_ela_descansa()
    {
        var stick = new StickScale();
        stick.Read(Pack(2200, 2000));
        Assert.True(stick.Read(Pack(2000, 2000)).X < -0.05);
        for (var i = 0; i < 101; i++) stick.Read(Pack(2000 + (i % 3), 2000));
        Assert.Equal((0, 0), stick.Read(Pack(2000, 2000)));
        // Segurar até a borda, parado, não vira meio.
        for (var i = 0; i < 200; i++) stick.Read(Pack(3200, 2000));
        Assert.Equal(1, stick.Read(Pack(3200, 2000)).X, 6);
    }

    [Fact]
    public void Fechar_tira_os_controles_e_ignora_o_que_chega_depois()
    {
        var room = new Room();
        var one = room.Connect("l", JoyConSide.Left);
        room.Move(one, Single);
        room.Hub.Dispose();
        Assert.True(room.Pads[0].Disposed && room.Source.Disposed);
        room.Move(one, Single);
        room.Source.Leave(one);
        room.Connect("r", JoyConSide.Right);
        Assert.Single(room.Pads);
    }

    private static byte[] Pack(int x, int y) => [(byte)x, (byte)((x >> 8) | (y << 4)), (byte)(y >> 4)];

    private sealed class Room : IVirtualPads
    {
        public Room(string[]? known = null, bool installed = true)
        {
            Installed = installed;
            Hub = new JoyConHub([Source], this, known ?? [], Remembered.Add, _ => { });
        }

        public FakeSource Source { get; } = new();
        public JoyConHub Hub { get; }
        public List<string> Remembered { get; } = [];
        public List<FakePad> Pads { get; } = [];
        public bool Installed { get; set; }
        public bool NotYet { get; set; }
        public bool Refuse { get; set; }

        public IVirtualPad Plug()
        {
            if (Refuse) throw new IOException("recusado");
            Pads.Add(new FakePad(this, Pads.Count));
            return Pads[^1];
        }

        public FakeJoyCon Connect(string id, JoyConSide side)
        {
            var joyCon = new FakeJoyCon(id, side);
            Source.Arrive(joyCon);
            return joyCon;
        }

        public void Move(FakeJoyCon joyCon, JoyConButtons buttons) => Source.Move(joyCon, new JoyConState(buttons, 0, 0));
    }

    private sealed class FakePad(Room room, int slot) : IVirtualPad
    {
        public List<GamepadState> Sent { get; } = [];
        public bool Disposed { get; private set; }
        public bool Broken { get; set; }
        public int? Slot => room.NotYet ? null : slot;

        public bool Send(GamepadState state)
        {
            if (Broken) throw new IOException("sumiu");
            if (room.NotYet) return false;
            Sent.Add(state);
            return true;
        }

        public void Dispose() => Disposed = true;
    }

    private sealed class FakeJoyCon(string id, JoyConSide side) : IJoyCon
    {
        public string Id => id;
        public JoyConSide Side => side;
        public int? Player { get; private set; }

        public void ShowPlayer(int player) => Player = player;
    }

    private sealed class FakeSource : IJoyConSource
    {
        public event Action<IJoyCon>? Arrived;
        public event Action<IJoyCon, JoyConState>? Moved;
        public event Action<IJoyCon>? Left;

        public bool Available => true;
        public bool Stale { get; set; }

        public Task ForgetStaleAsync()
        {
            Stale = false;
            return Task.CompletedTask;
        }

        public bool NewOnes { get; private set; }
        public IReadOnlyCollection<string> Known { get; private set; } = [];
        public bool Disposed { get; private set; }

        public void Search(bool newOnes, IReadOnlyCollection<string> known) => (NewOnes, Known) = (newOnes, known);
        public void Arrive(IJoyCon joyCon) => Arrived?.Invoke(joyCon);
        public void Move(IJoyCon joyCon, JoyConState state) => Moved?.Invoke(joyCon, state);
        public void Leave(IJoyCon joyCon) => Left?.Invoke(joyCon);
        public void Dispose() => Disposed = true;
    }
}
