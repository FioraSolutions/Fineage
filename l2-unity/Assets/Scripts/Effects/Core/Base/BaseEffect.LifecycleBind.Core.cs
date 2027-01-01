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
    /// <summary>
    /// Host retains the effect GameObject (no scheduled destroy on <see cref="Play"/>) while particle
    /// streams keep authored cast-window / periodic burst timing (DOT bleed, FloatingRoot AutoReset).
    /// </summary>
    public void BindGameObjectLifetimeToHost()
    {
        _lifetimeOwnedByHost = true;
        CancelInvoke(nameof(BeginFadeOut));
    }

    public void BindLifetimeToHost()
    {
        ParticleGroupV2[] groups = GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            if (group != null && group.HasEmissionStarted && !group.RuntimeHostOwnedBindActive && !group.IsHostOwnedEmission)
            {
                Debug.LogError(
                    "[BaseEffect] BindLifetimeToHost on '" + name
                    + "' after particle stream '" + group.name
                    + "' already started without host-owned emission (early Start via active Instantiate + ParticleGroupV2.Update).");
            }
        }

        _lifetimeOwnedByHost = true;
        CancelInvoke(nameof(BeginFadeOut));
        ParticleEmitterV2.BindHostOwnedEmission(transform);
    }

    public void ClearLifetimeHostBinding()
    {
        _lifetimeOwnedByHost = false;
        CancelInvoke(nameof(BeginFadeOut));
        ParticleEmitterV2.ClearRuntimeHostOwnedBind(transform);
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
