using UnityEngine;

/// <summary>
/// Captured at projectile part spawn so a delayed OnAnimationShoot launch still uses the cast that spawned the orb,
/// not a later pooled/context reuse (#2758 CL-5).
/// </summary>
public sealed class ProjectileLaunchCastSnapshot : MonoBehaviour
{
    public int CasterObjectId;
    public ulong CastGeneration;

    public static void Capture(GameObject go, EffectResolveContext context)
    {
        if (go == null || context == null)
            return;

        ProjectileLaunchCastSnapshot snap = go.GetComponent<ProjectileLaunchCastSnapshot>();
        if (snap == null)
            snap = go.AddComponent<ProjectileLaunchCastSnapshot>();
        snap.CasterObjectId = context.CasterUserId;
        snap.CastGeneration = context.CastGeneration;
    }

    public static bool TryRead(GameObject go, out int casterObjectId, out ulong castGeneration)
    {
        casterObjectId = 0;
        castGeneration = 0;
        if (go == null)
            return false;

        ProjectileLaunchCastSnapshot snap = go.GetComponent<ProjectileLaunchCastSnapshot>();
        if (snap == null)
            return false;

        casterObjectId = snap.CasterObjectId;
        castGeneration = snap.CastGeneration;
        return true;
    }
}