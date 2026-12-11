using NUnit.Framework;

/// <summary>
/// Quest arrow regression (#2130 follow-up): e_u088_a must keep emitting while the player is
/// away from the target, and stop only at the 128 UU arrival. Its emitters are UC
/// RespawnDeadParticles=true with no cast window once the host owns the lifetime, so the
/// lifetime policy must keep recycling them; the arrival burst e_u088_b stays one-shot.
/// </summary>
public sealed class EmitterLifetimePolicyEditModeTests
{
    [Test]
    public void HostOwnedAuthoredRespawnRecyclesSlots()
    {
        // e_u088_a Ar00/Ar01/CoreGl: respawn=true, host-owned at runtime → loops.
        Assert.IsTrue(EmitterLifetimePolicy.RespawnsInHostOwnedEmission(
            authoredRespawn: true, hostOwnedAtPrefab: false, explicitSlotRecycle: false));
    }

    [Test]
    public void HostOwnedAuthoredNoRespawnStaysOneShot()
    {
        // e_u088_a Ini / RingGl / BeamRes and the whole e_u088_b burst: play once.
        Assert.IsFalse(EmitterLifetimePolicy.RespawnsInHostOwnedEmission(
            authoredRespawn: false, hostOwnedAtPrefab: false, explicitSlotRecycle: false));
    }

    [Test]
    public void FlightTrailPrefabRecyclesEvenWithoutAuthoredRespawn()
    {
        // NSkillProjectile _fl baked prefab: host-owned at prefab, authored respawn=false.
        Assert.IsTrue(EmitterLifetimePolicy.RespawnsInHostOwnedEmission(
            authoredRespawn: false, hostOwnedAtPrefab: true, explicitSlotRecycle: false));
    }

    [Test]
    public void ExplicitSlotRecycleBindsTrailingRuntime()
    {
        // Home-flight composite binds recycling at runtime, not in the prefab.
        Assert.IsTrue(EmitterLifetimePolicy.RespawnsInHostOwnedEmission(
            authoredRespawn: false, hostOwnedAtPrefab: false, explicitSlotRecycle: true));
    }

    [Test]
    public void CastWindowBurstNeverRespawns()
    {
        Assert.IsFalse(EmitterLifetimePolicy.RespawnsInCastWindow(hasFixedDuration: true, authoredRespawn: true));
        Assert.IsTrue(EmitterLifetimePolicy.RespawnsInCastWindow(hasFixedDuration: false, authoredRespawn: true));
        Assert.IsFalse(EmitterLifetimePolicy.RespawnsInCastWindow(hasFixedDuration: false, authoredRespawn: false));
    }
}
