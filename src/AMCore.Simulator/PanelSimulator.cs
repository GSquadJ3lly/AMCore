using AMCore.Domain;

namespace AMCore.Simulator;

/// <summary>Lokaler Signalgenerator ohne Verbindung zu einer Anlage.</summary>
public sealed class PanelSimulator(TimeProvider clock)
{
    public SimulatedSignal Emit(long assetId, SignalKind kind) =>
        new(Guid.NewGuid(), assetId, kind, clock.GetUtcNow());
}
