using UnityEngine;

/// <summary>MonoBehaviour host for <see cref="IWorldDomainSink"/> destroy tests (#2825).</summary>
public sealed class TestWorldDomainSinkHost : MonoBehaviour, IWorldDomainSink
{
    public void ApplyMoveTo(DomainMoveTo move) { }

    public void ApplyPositionCorrection(int objectId, Vector3 position, int heading = -1) { }

    public void ApplyStopMove(DomainStopMove stop) { }

    public void ApplyKnownlistAdd(DomainKnownlistAdd add) { }

    public void ApplyPlayerSpawned(DomainPlayerSpawned spawned) { }

    public void ApplyStatsChanged(DomainStatsChanged changed) { }

    public void FlushKnownlist() { }
}