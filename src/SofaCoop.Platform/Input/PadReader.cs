using SofaCoop.Core;

namespace SofaCoop.Platform.Input;

/// <summary>Todos os controles que o SofaCoop entende, numa lista só.</summary>
/// <param name="ownPads">Quantos controles de Xbox o próprio SofaCoop está mostrando ao Windows.</param>
public sealed class PadReader(Func<int>? ownPads = null) : IPadReader, IDisposable
{
    private readonly XInputReader _xbox = new();
    private readonly PlayStationReader _playStation = new(ownPads ?? (() => 0));
    private readonly PadSlots _slots = new();

    public IReadOnlyList<PadState> Read() => _slots.Merge(_xbox.Read(), _playStation.Read());

    public void Dispose() => _playStation.Dispose();
}
