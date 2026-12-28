using System.Collections.Generic;
using UnityEngine;

public static partial class SpawnFrameBudget
{
    public static void ClearCancel(int objectId)
    {
        Cancelled.Remove(objectId);
    }

    public static void Cancel(int objectId)
    {
        Cancelled.Add(objectId);
    }

    public static bool IsCancelled(int objectId)
    {
        return Cancelled.Contains(objectId);
    }

    /// <summary>
    /// Stale deferred spawns and async model loads must respect <see cref="WorldSessionGeneration"/> because
    /// <see cref="ClearAllCancelled"/> drops delete-object marks at session end.
    /// </summary>
    public static bool ShouldSuppressSpawn(int objectId, uint sessionGeneration)
    {
        if (!WorldSessionGeneration.Matches(sessionGeneration))
            return true;
        return IsCancelled(objectId);
    }

    /// <summary>Clears per-object spawn cancels when ending a world session (generation bump invalidates stale async work).</summary>
    public static void ClearAllCancelled()
    {
        Cancelled.Clear();
    }

    static void Sync()
    {
        if (_frame != Time.frameCount)
            BeginFrame();
    }

#if UNITY_EDITOR
    /// <summary>EditMode tests may share one Unity frame across fixtures; reset budget so each harness starts fresh.</summary>
    public static void ForceResetFrameCountersForEditModeTests()
    {
        _frame = -1;
        _used = 0;
        _spawned = 0;
        _deferred = 0;
        _reused = 0;
    }
#endif
}
