namespace SofaCoop.Core.JoyCons;

/// <summary>Um Joy-Con conectado, de qualquer geração.</summary>
public interface IJoyCon
{
    /// <summary>O mesmo a cada vez que este Joy-Con volta.</summary>
    string Id { get; }

    JoyConSide Side { get; }

    /// <summary>Não espera: luz é enfeite e não pode segurar os botões.</summary>
    void ShowPlayer(int player);
}

/// <summary>Quem procura e conecta Joy-Cons. Os avisos vêm de qualquer thread.</summary>
public interface IJoyConSource : IDisposable
{
    event Action<IJoyCon>? Arrived;

    event Action<IJoyCon, JoyConState>? Moved;

    event Action<IJoyCon>? Left;

    /// <summary>Falso com o Bluetooth desligado ou ausente.</summary>
    bool Available { get; }

    /// <summary>Há um pareado no Windows que não conecta, como acontece depois de usá-lo num console.</summary>
    bool Stale { get; }

    /// <summary>Desfaz no Windows o pareamento dos que não conectam, para parear de novo com SYNC.</summary>
    Task ForgetStaleAsync();

    /// <param name="newOnes">Aceitar Joy-Con com o SYNC apertado, que nunca esteve aqui.</param>
    /// <param name="known">Aceitar de volta, só com um botão, os desta lista.</param>
    void Search(bool newOnes, IReadOnlyCollection<string> known);
}

/// <summary>Controle de Xbox criado por programa. Sai do Windows ao ser descartado.</summary>
public interface IVirtualPad : IDisposable
{
    /// <summary>Número que o Windows deu, de 0 a 3. Nulo enquanto não souber.</summary>
    int? Slot { get; }

    /// <returns>Falso se não deu desta vez: tente de novo.</returns>
    /// <exception cref="IOException">O controle não existe mais.</exception>
    bool Send(GamepadState state);
}

public interface IVirtualPads
{
    /// <summary>Falso sem o componente que cria controles.</summary>
    bool Installed { get; }

    IVirtualPad Plug();
}

/// <param name="Slot">Número do controle no Windows, de 0 a 3. Nulo enquanto não souber.</param>
/// <param name="Pair">Falso para um Joy-Con só, deitado.</param>
/// <param name="Side">Qual, quando é um só.</param>
/// <param name="Missing">Desligou ou se afastou; o lugar continua guardado.</param>
public sealed record JoyConPlayer(int? Slot, bool Pair, JoyConSide Side, bool Missing);

/// <param name="Ready">O componente que cria controles está instalado.</param>
/// <param name="Bluetooth">O Bluetooth está ligado.</param>
/// <param name="Players">Quem já escolheu como joga.</param>
/// <param name="Waiting">Conectados que ainda não escolheram.</param>
/// <param name="Stale">Há um pareado no Windows que não conecta.</param>
public sealed record JoyConStatus(bool Ready, bool Bluetooth, IReadOnlyList<JoyConPlayer> Players, IReadOnlyList<JoyConSide> Waiting, bool Stale = false);

public interface IJoyConHub
{
    JoyConStatus Status { get; }

    /// <summary>A tela de conectar está aberta.</summary>
    bool Searching { get; set; }

    /// <summary>Falso com o launcher minimizado: aí só procura quem caiu no meio do jogo.</summary>
    bool InFront { get; set; }

    /// <summary>Todos escolhem de novo quem joga com quê.</summary>
    void Regroup();

    /// <summary>Esquece os que estão pareados no Windows e não conectam.</summary>
    Task ForgetStaleAsync();

    /// <summary>Chamar algumas vezes por segundo: repete o que o Windows recusou e percebe o componente recém-instalado.</summary>
    void Tick();
}

/// <summary>
/// Junta Joy-Cons em jogadores do jeito do Switch: L e R juntos formam um par; SL e SR usam um só, deitado.
/// Cada jogador vira um controle de Xbox. Quem cai volta para o mesmo lugar, e o controle dele não some do jogo.
/// </summary>
public sealed class JoyConHub : IJoyConHub, IDisposable
{
    private const int MaxPlayers = 4;
    private readonly Lock _gate = new();
    private readonly IReadOnlyList<IJoyConSource> _sources;
    private readonly IVirtualPads _pads;
    private readonly HashSet<string> _known;
    private readonly Action<string> _remember;
    private readonly Action<string> _log;
    private readonly Dictionary<string, (IJoyCon JoyCon, JoyConState State)> _connected = new(StringComparer.Ordinal);
    private readonly List<Seat> _seats = [];
    private (bool, bool, string) _asked;
    private bool _searching;
    private bool _inFront = true;
    private bool _closed;

    /// <param name="sources">Um para cada geração.</param>
    /// <param name="pads">Quem cria os controles de Xbox.</param>
    /// <param name="known">Joy-Cons que já estiveram aqui.</param>
    /// <param name="remember">Recebe um Joy-Con novo, para a próxima vez.</param>
    /// <param name="log">Registro.</param>
    public JoyConHub(IReadOnlyList<IJoyConSource> sources, IVirtualPads pads, IEnumerable<string> known, Action<string> remember, Action<string> log)
    {
        (_sources, _pads, _remember, _log) = (sources, pads, remember, log);
        _known = new HashSet<string>(known, StringComparer.Ordinal);
        foreach (var source in sources)
        {
            source.Arrived += OnArrived;
            source.Moved += OnMoved;
            source.Left += OnLeft;
        }

        Search();
    }

    public JoyConStatus Status
    {
        get
        {
            var ready = _pads.Installed;
            lock (_gate)
            {
                return new JoyConStatus(ready, _sources.Any(s => s.Available),
                    [.. _seats.Select(s => new JoyConPlayer(s.Pad.Slot, s.Right is not null && s.Left is not null, s.Left is null ? JoyConSide.Right : JoyConSide.Left, s.Members.Any(id => !_connected.ContainsKey(id))))],
                    [.. Free().Select(c => c.JoyCon.Side).Order()], _sources.Any(s => s.Stale));
            }
        }
    }

    public bool Searching
    {
        get => _searching;
        set
        {
            _searching = value;
            Search();
        }
    }

    public bool InFront
    {
        get => _inFront;
        set
        {
            if (_inFront == value) return;
            _inFront = value;
            Search();
        }
    }

    public void Regroup()
    {
        lock (_gate)
        {
            foreach (var seat in _seats) seat.Pad.Dispose();
            _seats.Clear();
        }

        Search();
    }

    public Task ForgetStaleAsync() => Task.WhenAll(_sources.Select(s => s.ForgetStaleAsync()));

    public void Tick()
    {
        lock (_gate)
        {
            // Quem caiu não manda mais nada: sem isto, um "solta tudo" recusado deixaria o botão preso.
            foreach (var seat in _seats.ToList()) Send(seat);
        }

        Search();
    }

    /// <summary>Sem o componente que cria controles, não adianta procurar.</summary>
    private void Search()
    {
        var ready = _pads.Installed;
        lock (_gate)
        {
            if (_closed) return;
            var lost = _seats.SelectMany(s => s.Members).Where(id => !_connected.ContainsKey(id));
            var known = !ready ? [] : (_inFront ? _known.Where(id => !_connected.ContainsKey(id)) : lost).Order(StringComparer.Ordinal).ToList();
            var ask = (ready && _searching, known.Count > 0, string.Join('|', known));
            if (ask == _asked) return;
            _asked = ask;
            foreach (var source in _sources) source.Search(ask.Item1, known);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            foreach (var seat in _seats) seat.Pad.Dispose();
            _seats.Clear();
        }

        // Fora da trava: fechar uma conexão avisa a saída de volta para cá.
        foreach (var source in _sources) source.Dispose();
    }

    private void OnArrived(IJoyCon joyCon)
    {
        bool isNew;
        lock (_gate)
        {
            if (_closed) return;
            _connected[joyCon.Id] = (joyCon, default);
            isNew = _known.Add(joyCon.Id);
            if (_seats.Find(s => s.Has(joyCon.Id)) is { } seat) seat.Lit = null;
        }

        if (isNew) _remember(joyCon.Id);
        Search();
    }

    private void OnLeft(IJoyCon joyCon)
    {
        lock (_gate)
        {
            // Pode ter voltado por outra conexão antes de a velha avisar que caiu.
            if (_closed || !_connected.TryGetValue(joyCon.Id, out var current) || current.JoyCon != joyCon) return;
            _connected.Remove(joyCon.Id);
            // Solta tudo, para o boneco não sair andando sozinho.
            if (_seats.Find(s => s.Has(joyCon.Id)) is { } seat) Send(seat);
        }

        Search();
    }

    private void OnMoved(IJoyCon joyCon, JoyConState state)
    {
        lock (_gate)
        {
            if (_closed || !_connected.TryGetValue(joyCon.Id, out var current) || current.JoyCon != joyCon) return;
            _connected[joyCon.Id] = (joyCon, state);
            var seat = _seats.Find(s => s.Has(joyCon.Id)) ?? Choose(joyCon, state);
            if (seat is not null) Send(seat);
        }
    }

    private IEnumerable<(IJoyCon JoyCon, JoyConState State)> Free() => _connected.Values.Where(c => !_seats.Any(s => s.Has(c.JoyCon.Id)));

    private Seat? Choose(IJoyCon joyCon, JoyConState state)
    {
        if (_seats.Count == MaxPlayers) return null;
        string? left = null, right = null;
        if (state.Buttons.HasFlag(JoyConButtons.Sl | JoyConButtons.Sr))
        {
            if (joyCon.Side == JoyConSide.Left) left = joyCon.Id;
            else right = joyCon.Id;
        }
        else if (HoldsTop(state) && Free().FirstOrDefault(c => c.JoyCon.Side != joyCon.Side && HoldsTop(c.State)).JoyCon is { } other)
        {
            (left, right) = joyCon.Side == JoyConSide.Left ? (joyCon.Id, other.Id) : (other.Id, joyCon.Id);
        }
        else return null;

        try
        {
            var seat = new Seat(_pads.Plug(), left, right);
            _seats.Add(seat);
            _log($"Joy-Con: jogador novo, {(seat.Members.Count() == 2 ? "par" : "um só")}");
            return seat;
        }
        catch (IOException ex)
        {
            _log($"Joy-Con: o Windows não criou o controle: {ex.Message}");
            return null;
        }
    }

    private static bool HoldsTop(JoyConState state) => (state.Buttons & (JoyConButtons.Shoulder | JoyConButtons.Trigger)) != 0;

    private void Send(Seat seat)
    {
        var (left, right) = (StateOf(seat.Left), StateOf(seat.Right));
        if (!seat.Released)
        {
            // Os botões da escolha não podem virar ação no jogo.
            if ((left.Buttons | right.Buttons) != JoyConButtons.None) return;
            seat.Released = true;
        }

        var output = seat.Left is null ? JoyConMapper.Sideways(JoyConSide.Right, right)
            : seat.Right is null ? JoyConMapper.Sideways(JoyConSide.Left, left)
            : JoyConMapper.Pair(left, right);
        try
        {
            // Joy-Con manda o mesmo estado dezenas de vezes por segundo.
            if (seat.Sent != output)
            {
                if (!seat.Pad.Send(output)) return;
                seat.Sent = output;
            }

            if (seat.Lit is not null || seat.Pad.Slot is not { } slot) return;
            // A luz mostra o mesmo número da tela.
            seat.Lit = slot;
            foreach (var id in seat.Members)
                if (_connected.TryGetValue(id, out var member)) member.JoyCon.ShowPlayer(slot);
        }
        catch (IOException ex)
        {
            _log($"Joy-Con: o controle criado parou de responder: {ex.Message}");
            seat.Pad.Dispose();
            _seats.Remove(seat);
        }
    }

    private JoyConState StateOf(string? id) => id is not null && _connected.TryGetValue(id, out var member) ? member.State : default;

    private sealed class Seat(IVirtualPad pad, string? left, string? right)
    {
        public IVirtualPad Pad { get; } = pad;
        public string? Left { get; } = left;
        public string? Right { get; } = right;
        public bool Released { get; set; }
        public int? Lit { get; set; }
        public GamepadState? Sent { get; set; }
        public IEnumerable<string> Members => new[] { Left, Right }.OfType<string>();

        public bool Has(string id) => Left == id || Right == id;
    }
}

/// <summary>Para onde não há Joy-Con, como nos testes de tela.</summary>
public sealed class NoJoyCons : IJoyConHub
{
    public JoyConStatus Status { get; } = new(true, true, [], []);

    public bool Searching { get; set; }

    public bool InFront { get; set; }

    public void Regroup()
    {
    }

    public Task ForgetStaleAsync() => Task.CompletedTask;

    public void Tick()
    {
    }
}
