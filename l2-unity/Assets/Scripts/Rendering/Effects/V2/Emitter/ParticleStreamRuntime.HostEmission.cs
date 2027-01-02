using UnityEngine;

public sealed partial class ParticleStreamRuntime
{
    public bool HasEmissionStarted => _state != EmitterState.Idle;

    public bool HasUnboundedEmissionWindow => float.IsPositiveInfinity(_emissionEndsAt);

    /// <summary>
    /// Extends an already-emitting stream to host-owned (+inf) emission. Never revives
    /// <see cref="EmitterState.Complete"/> or <see cref="EmitterState.Draining"/> streams.
    /// </summary>
    public bool TryApplyHostOwnedEmissionToActiveStream()
    {
        if (_state == EmitterState.Complete || _state == EmitterState.Draining)
        {
            return false;
        }

        if (_state == EmitterState.Idle)
        {
            return true;
        }

        _emissionEndsAt = float.PositiveInfinity;
        return true;
    }
}