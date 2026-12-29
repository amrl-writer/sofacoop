using SofaCoop.Core;

namespace SofaCoop.Platform.Input;

/// <summary>Todos os controles que o SofaCoop entende, numa lista só.</summary>
public sealed class PadReader : IPadReader, IDisposable
{
    private readonly XInputReader _xbox = new();
    private readonly PlayStationReader _playStation = new();
    private readonly PadSlots _slots = new();

    public IReadOnlyList<PadState> Read() => _slots.Merge(_xbox.Read(), _playStation.Read());

    public void Dispose() => _playStation.Dispose();
}
