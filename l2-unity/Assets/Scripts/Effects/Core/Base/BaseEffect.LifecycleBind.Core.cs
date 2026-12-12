using UnityEngine;
using System;
using System.Text;

public abstract partial class BaseEffect
{
    /// <summary>
    /// The host owns the effect: it is not destroyed by its own timer, and its emitters keep
    /// emitting until the host stops or destroys the GO (UE2 emitter with an unbounded
    /// EmitTime: e_u088_a quest arrow, e_u093_a click locator, NPC deco, world emitters).
    /// Without the emission bind, a cast-window prefab drains after its authored Duration and
    /// fades out while the host is still alive.
    /// </summary>
    public void BindLifetimeToHost()
    {
        _lifetimeOwnedByHost = true;
        CancelInvoke(nameof(BeginFadeOut));
        ParticleEmitterV2.BindHostOwnedEmission(transform);
    }

    public void BindLifetimeToProjectile()
    {
        _lifetimeOwnedByProjectile = true;
        CancelInvoke(nameof(BeginFadeOut));
    }

    public void BindLifetimeToAuthoredStreams()
    {
        _lifetimeOwnedByAuthoredStreams = true;
        CancelInvoke(nameof(BeginFadeOut));
    }

    public void PrepareDestroyOnHomeArrival()
    {
        _deferDestroyUntilHomeArrival = true;
        CancelInvoke(nameof(BeginFadeOut));
    }
}
