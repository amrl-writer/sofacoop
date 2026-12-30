namespace SofaCoop.Core;

/// <summary>
/// Junta controles de Xbox, que já têm número do Windows, com os de PlayStation, que não têm.
/// Cada controle de PlayStation fica com o primeiro número livre. Só troca se o Windows der esse número a um de Xbox.
/// </summary>
public sealed class PadSlots
{
    private const int Count = 4;
    private readonly Dictionary<string, int> _assigned = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="xbox">Controles com número fixo.</param>
    /// <param name="others">Controles sem número, pela identificação do aparelho. O número que trazem é ignorado.</param>
    public IReadOnlyList<PadState> Merge(IReadOnlyList<PadState> xbox, IReadOnlyList<(string Device, PadState State)> others)
    {
        var taken = xbox.Select(p => p.Slot).ToHashSet();
        foreach (var (device, slot) in _assigned.ToList())
            if (taken.Contains(slot) || !others.Any(o => o.Device.Equals(device, StringComparison.OrdinalIgnoreCase))) _assigned.Remove(device);
        taken.UnionWith(_assigned.Values);

        var all = new List<PadState>(xbox);
        foreach (var (device, state) in others)
        {
            if (!_assigned.TryGetValue(device, out var slot))
            {
                slot = Enumerable.Range(0, Count).FirstOrDefault(i => !taken.Contains(i), Count);
                if (slot == Count) continue;
                _assigned[device] = slot;
                taken.Add(slot);
            }

            all.Add(state with { Slot = slot, Id = device });
        }

        return [.. all.OrderBy(p => p.Slot)];
    }
}
