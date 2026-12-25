using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public partial class CompositeEffectV2 : CompositePrefabEffect
{
    protected override void OnTimedCompositeDestroy()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LogV2TaDestroyState("before flush");
#endif
        // Launch flying orbs before DestroyOwnedV2Parts (which would kill them).
        // Do NOT spawn late cast FX (cs / OnAnimationShoot independents) here — that
        // fires the "hit flash" on the caster at HitTime when AnimationShoot was missed.
        RefreshV2Context();
        // Safety net: a cast cancelled before release never flush-spawns pending parts on destroy. Normal timeout /
        // scene unload / completed casts have no cancel mark and keep the existing flush behavior.
        if (_suppressPendingFlushOnCancel)
        {
            _pendingDelayed.Clear();
            _pendingHitCollider.Clear();
            _pendingAnimationShoot.Clear();
        }
        else
        {
            ProcessV2ShootShotsOnly("destroy-flush");
            FlushPendingDelayedIndependentParts();
            FlushPendingHitAtCastEnd();
        }
        UnsubscribeV2Shoot();
        UnsubscribeV2Hit();
        StopAndClearCoroutine(ref _v2PendingRoutine);
        StopAndClearCoroutine(ref _v2ShootWatchdogRoutine);
        DestroyOwnedV2Parts();
        ClearV2Runtime();
        base.OnTimedCompositeDestroy();
    }

    void DestroyOwnedV2Parts()
    {
        foreach (KeyValuePair<CompositePart, BaseEffect> pair in _spawned)
        {
            if (pair.Value == null ||
                _launchedProjectiles.Contains(pair.Key) ||
                (pair.Key != null && pair.Key.OutlivesComposite))
            {
                continue;
            }

            Destroy(pair.Value.gameObject);
        }
    }
}

public partial class CompositeEffectV2
{
    bool _suppressPendingFlushOnCancel;

    /// <summary>
    /// The owning cast ended before release by cancel / interrupt / death / supersede / despawn: forget every pending
    /// delayed independent part, pending OnHitCollider part and pending AnimationShoot part, here and in nested
    /// composites (children and spawned part instances, which may not be parented under this root).
    /// Already spawned / launched parts are left alone. Returns the number of pending entries dropped.
    /// </summary>
    public int DiscardPendingPartsOnCancel()
    {
        int cleared = 0;
        var visited = new System.Collections.Generic.HashSet<CompositeEffectV2>();
        DiscardPendingPartsOnCancelRecursive(visited, ref cleared);
        return cleared;
    }

    void DiscardPendingPartsOnCancelRecursive(System.Collections.Generic.HashSet<CompositeEffectV2> visited, ref int cleared)
    {
        if (!visited.Add(this))
            return;
        _suppressPendingFlushOnCancel = true;
        cleared += _pendingDelayed.Count + _pendingHitCollider.Count + _pendingAnimationShoot.Count;
        _pendingDelayed.Clear();
        _pendingHitCollider.Clear();
        _pendingAnimationShoot.Clear();
        StopAndClearCoroutine(ref _v2PendingRoutine);

        CompositeEffectV2[] children = GetComponentsInChildren<CompositeEffectV2>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] != null && children[i] != this)
                children[i].DiscardPendingPartsOnCancelRecursive(visited, ref cleared);
        }

        foreach (System.Collections.Generic.KeyValuePair<CompositePart, BaseEffect> pair in _spawned)
        {
            BaseEffect instance = pair.Value;
            if (instance == null)
                continue;
            if (pair.Key != null && _launchedProjectiles.Contains(pair.Key))
                continue;
            CompositeEffectV2[] nested = instance.GetComponentsInChildren<CompositeEffectV2>(true);
            for (int i = 0; i < nested.Length; i++)
            {
                if (nested[i] != null)
                    nested[i].DiscardPendingPartsOnCancelRecursive(visited, ref cleared);
            }
        }
    }
}
