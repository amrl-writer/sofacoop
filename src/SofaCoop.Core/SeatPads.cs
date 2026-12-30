namespace SofaCoop.Core;

/// <summary>
/// Qual controle é de quem durante a partida. Segue o aparelho, não o número: quando alguém liga mais um controle,
/// os números podem mudar, e ninguém pode acordar na tela do outro.
/// </summary>
/// <param name="slots">O número do controle de cada jogador ao abrir, ou nulo para quem usa teclado e mouse.</param>
public sealed class SeatPads(IReadOnlyList<int?> slots)
{
    private readonly string?[] _owners = new string?[slots.Count];
    private bool _started;

    /// <returns>O controle de cada jogador, ou nulo se estiver desligado.</returns>
    public IReadOnlyList<PadState?> Match(IReadOnlyList<PadState> pads)
    {
        if (!_started)
            for (var i = 0; i < slots.Count; i++) _owners[i] = pads.FirstOrDefault(p => p.Slot == slots[i])?.Id;
        _started = true;

        var found = _owners.Select(id => id is null ? null : pads.FirstOrDefault(p => p.Id == id)).ToArray();
        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i] is null || found[i] is not null) continue;
            // Acabou a pilha ou o controle nunca foi ligado: vale o primeiro sem dono em que alguém apertar um botão.
            if (pads.FirstOrDefault(p => p.Buttons != PadButtons.None && !_owners.Contains(p.Id)) is not { } spare) continue;
            _owners[i] = spare.Id;
            found[i] = spare;
        }

        return found;
    }
}
