using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// #2457: the target's HP from StatusUpdate must not drop before the attack visibly lands. The server resolves each
/// hit (for Dual/Fist the 2nd hit at 0.50 of the cycle) and sends StatusUpdate at once, while the client shows the hit
/// only at the clip's AnimNotify_AttackShot (2nd shot ~0.60). An HP decrease of a target whose attack rows are still
/// booked and not yet presented is held here and applied when that row is presented
/// (<see cref="HitManager.PresentHitAtAttackShot"/> / arrow arrival / flush at clip end). A held value is never kept
/// forever: it is applied when the swing is dropped, when the world clears, or after <see cref="TimeoutSeconds"/>.
/// </summary>
public static class DeferredTargetHp
{
    public const float TimeoutSeconds = 3f;

    sealed class TargetState
    {
        /// <summary>Booked damaging rows not yet presented.</summary>
        public int Unpresented;
        /// <summary>Rows presented before their StatusUpdate arrived; the next drop applies at once.</summary>
        public int PresentedAwaitingHp;
        public readonly List<double> Held = new List<double>();
        public Entity Entity;
        public float HeldSince;
    }

    static readonly Dictionary<int, TargetState> States = new Dictionary<int, TargetState>();
    static readonly List<int> Scratch = new List<int>();

    static TargetState Get(int targetId, bool create)
    {
        TargetState st;
        if (!States.TryGetValue(targetId, out st) && create)
        {
            st = new TargetState();
            States[targetId] = st;
        }
        return st;
    }

    static void Prune(int targetId, TargetState st)
    {
        if (st.Unpresented <= 0 && st.PresentedAwaitingHp <= 0 && st.Held.Count == 0)
            States.Remove(targetId);
    }

    /// <summary>An Attack packet booked <paramref name="damagingRows"/> damaging rows against the target.</summary>
    public static void BookRows(int targetId, int damagingRows)
    {
        if (targetId <= 0 || damagingRows <= 0)
            return;
        TargetState st = Get(targetId, true);
        st.Unpresented += damagingRows;
    }

    /// <summary>One booked row of the target was presented (AttackShot, arrow arrival, or flush).</summary>
    public static void OnRowPresented(int targetId)
    {
        TargetState st = Get(targetId, false);
        if (st == null || st.Unpresented <= 0)
            return;
        st.Unpresented--;
        if (st.Held.Count > 0)
        {
            ApplyHeld(st, 0);
            st.Held.RemoveAt(0);
        }
        else
        {
            st.PresentedAwaitingHp++;
        }
        Prune(targetId, st);
    }

    /// <summary>
    /// StatusUpdate CUR_HP for <paramref name="entity"/>. Returns true when the decrease is held (not applied yet).
    /// </summary>
    public static bool TryHoldHpDrop(Entity entity, int targetId, double newHp, float now)
    {
        if (entity == null || entity.Status == null || targetId <= 0)
            return false;
        TargetState st = Get(targetId, false);
        if (st == null)
            return false;
        if (newHp + 0.5 >= entity.Status.GetHp())
        {
            // Not a decrease (heal / same value): show any held older value first, then apply normally.
            FlushTarget(targetId);
            return false;
        }
        if (st.PresentedAwaitingHp > 0)
        {
            st.PresentedAwaitingHp--;
            Prune(targetId, st);
            return false;
        }
        if (st.Unpresented <= 0)
        {
            Prune(targetId, st);
            return false;
        }
        if (st.Held.Count == 0)
            st.HeldSince = now;
        st.Entity = entity;
        st.Held.Add(newHp);
        return true;
    }

    /// <summary>The swing was dropped without presenting its rows (attacker gone / dead): apply what is held.</summary>
    public static void ReleaseSwing(int targetId, int unpresentedRows)
    {
        TargetState st = Get(targetId, false);
        if (st == null)
            return;
        st.Unpresented = Mathf.Max(0, st.Unpresented - Mathf.Max(0, unpresentedRows));
        if (st.Unpresented == 0)
            FlushHeld(st);
        Prune(targetId, st);
    }

    /// <summary>Applies every held HP of the target now.</summary>
    public static void FlushTarget(int targetId)
    {
        TargetState st = Get(targetId, false);
        if (st == null)
            return;
        FlushHeld(st);
        st.Unpresented = 0;
        st.PresentedAwaitingHp = 0;
        States.Remove(targetId);
    }

    /// <summary>Applies held HP older than <see cref="TimeoutSeconds"/> so HP never hangs.</summary>
    public static void Tick(float now)
    {
        if (States.Count == 0)
            return;
        Scratch.Clear();
        foreach (KeyValuePair<int, TargetState> kv in States)
        {
            TargetState st = kv.Value;
            if (st.Held.Count > 0 && now - st.HeldSince >= TimeoutSeconds)
                Scratch.Add(kv.Key);
            else if (st.Entity == null && st.Held.Count > 0)
                Scratch.Add(kv.Key);
        }
        for (int i = 0; i < Scratch.Count; i++)
            FlushTarget(Scratch[i]);
        Scratch.Clear();
    }

    public static void ClearAll()
    {
        Scratch.Clear();
        foreach (KeyValuePair<int, TargetState> kv in States)
            Scratch.Add(kv.Key);
        for (int i = 0; i < Scratch.Count; i++)
            FlushTarget(Scratch[i]);
        Scratch.Clear();
        States.Clear();
    }

    public static int HeldCount(int targetId)
    {
        TargetState st = Get(targetId, false);
        return st == null ? 0 : st.Held.Count;
    }

    static void FlushHeld(TargetState st)
    {
        for (int i = 0; i < st.Held.Count; i++)
            ApplyHeld(st, i);
        st.Held.Clear();
    }

    static void ApplyHeld(TargetState st, int index)
    {
        if (st.Entity != null && st.Entity.Status != null)
            st.Entity.Status.SetHp(st.Held[index]);
    }
}
