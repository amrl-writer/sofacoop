namespace SofaCoop.Core;

/// <summary>
/// Qual controle é de quem durante a partida. Segue o aparelho, não o número: quando alguém liga mais um controle,
/// os números podem mudar, e ninguém pode acordar na tela do outro.
/// </summary>
/// <param name="slots">O número do controle de cada jogador ao abrir, ou nulo para quem usa teclado e mouse.</param>
public sealed class SeatPads(IReadOnlyList<int?> slots)
{
    private readonly PadState?[] _owners = new PadState?[slots.Count];
    private readonly int?[] _lastSlots = [.. slots];
    private bool _started;

    /// <returns>O controle de cada jogador, ou nulo se estiver desligado.</returns>
    public IReadOnlyList<PadState?> Match(IReadOnlyList<PadState> pads)
    {
        if (!_started)
            for (var i = 0; i < slots.Count; i++) _owners[i] = pads.FirstOrDefault(p => p.Slot == slots[i]);
        _started = true;

        var found = _owners.Select(owner => pads.FirstOrDefault(p => p.Id == owner?.Id)).ToArray();
        // O Windows só dá número aos de Xbox: outro aparelho pode voltar no lugar do que caiu. Quem voltar aperta um botão.
        for (var i = 0; i < slots.Count; i++)
            if (found[i] is null && _owners[i] is { PlayStation: false }) _owners[i] = null;

        // Acabou a pilha ou o controle nunca foi ligado: vale o primeiro sem dono em que alguém apertar um botão.
        foreach (var spare in pads.Where(p => p.Buttons != PadButtons.None && _owners.All(o => o?.Id != p.Id)))
        {
            var empty = Enumerable.Range(0, slots.Count).Where(i => slots[i] is not null && found[i] is null).ToList();
            if (empty.Count == 0) break;
            // Caíram dois: o número que cada um tinha é a melhor pista.
            var seat = empty.FirstOrDefault(i => _lastSlots[i] == spare.Slot, empty[0]);
            _owners[seat] = found[seat] = spare;
        }

        for (var i = 0; i < slots.Count; i++) _lastSlots[i] = found[i]?.Slot ?? _lastSlots[i];
        return found;
    }
}
