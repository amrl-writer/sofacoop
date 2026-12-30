using SofaCoop.Core;

namespace SofaCoop.Platform.Input;

/// <summary>Todos os controles que o SofaCoop entende, numa lista só.</summary>
/// <param name="ownPads">Quantos controles de Xbox o próprio SofaCoop está mostrando ao Windows.</param>
public sealed class PadReader(Func<int>? ownPads = null) : IPadReader, IDisposable
{
    private readonly XInputReader _xbox = new();
    private readonly PlayStationReader _playStation = new(ownPads ?? (() => 0));
    private readonly PadSlots _slots = new();
    private readonly Lock _gate = new();

    /// <summary>A tela e as cópias abertas leem ao mesmo tempo.</summary>
    public IReadOnlyList<PadState> Read()
    {
        lock (_gate) return _slots.Merge(_xbox.Read(), _playStation.Read());
    }

    public void Dispose() => _playStation.Dispose();
}
