using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pipeline cast (caster + generation) a skill visual, and every projectile launched from it, belongs to (#2870).
/// Stamped on the cast's visual root when the session starts and copied onto each part instance when it is spawned, so a
/// projectile that is unparented at launch still carries its own cast and its impact is routed to that cast, never to
/// another cast of the same caster that happens to be in flight.
/// </summary>
public sealed class SkillCastVisualTag : MonoBehaviour
{
    public int CasterObjectId { get; private set; }
    public ulong Generation { get; private set; }

    static int s_startingCaster;
    static ulong s_startingGeneration;
    static readonly HashSet<string> s_loggedMissingTag = new HashSet<string>();

    /// <summary>
    /// The visual root is only known once playback returns, but parts can spawn and launch inside that playback: while a
    /// cast's visuals start, spawned parts take this cast.
    /// </summary>
    public static void BeginStarting(int casterObjectId, ulong generation)
    {
        s_startingCaster = casterObjectId;
        s_startingGeneration = generation;
    }

    public static void EndStarting()
    {
        s_startingCaster = 0;
        s_startingGeneration = 0;
    }

    /// <summary>While <see cref="BeginStarting"/> is active, the cast id parts spawned during visual playback should carry.</summary>
    public static bool TryPeekStarting(out int casterObjectId, out ulong generation)
    {
        if (s_startingGeneration == 0)
        {
            casterObjectId = 0;
            generation = 0;
            return false;
        }

        casterObjectId = s_startingCaster;
        generation = s_startingGeneration;
        return true;
    }

    public static bool TryGetCast(GameObject go, out int casterObjectId, out ulong generation)
    {
        casterObjectId = 0;
        generation = 0;
        if (go == null)
            return false;

        SkillCastVisualTag tag = go.GetComponent<SkillCastVisualTag>();
        if (tag == null)
            tag = go.GetComponentInParent<SkillCastVisualTag>(true);
        if (tag == null || tag.Generation == 0)
            return false;

        casterObjectId = tag.CasterObjectId;
        generation = tag.Generation;
        return true;
    }

    public static void ValidateCastConsistency(GameObject projectilePrefab, int callerCasterObjectId, ulong callerCastGeneration)
    {
        if (projectilePrefab == null)
            return;
        if (!TryGetCast(projectilePrefab, out int tagCaster, out ulong tagGeneration))
            return;

        if (callerCasterObjectId > 0 && tagCaster != callerCasterObjectId)
        {
            Debug.LogError(
                "[ProjectileManager] SkillCastVisualTag caster mismatch prefab=" + projectilePrefab.name +
                " callerCaster=" + callerCasterObjectId + " tagCaster=" + tagCaster);
        }

        if (callerCastGeneration != 0 && tagGeneration != callerCastGeneration)
        {
            Debug.LogError(
                "[ProjectileManager] SkillCastVisualTag generation mismatch prefab=" + projectilePrefab.name +
                " callerGen=" + callerCastGeneration + " tagGen=" + tagGeneration);
        }
    }

    public static void Stamp(GameObject go, int casterObjectId, ulong generation)
    {
        if (go == null || casterObjectId <= 0 || generation == 0)
            return;
        SkillCastVisualTag tag = go.GetComponent<SkillCastVisualTag>();
        if (tag == null)
            tag = go.AddComponent<SkillCastVisualTag>();
        tag.CasterObjectId = casterObjectId;
        tag.Generation = generation;
    }

    /// <summary>Stamps <paramref name="root"/> and every descendant it has now.</summary>
    public static void StampTree(GameObject root, int casterObjectId, ulong generation)
    {
        if (root == null || casterObjectId <= 0 || generation == 0)
            return;
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null)
                Stamp(all[i].gameObject, casterObjectId, generation);
        }
    }

    /// <summary>Copies the cast of <paramref name="owner"/> (itself or an ancestor) onto the spawned part instance and its descendants.</summary>
    public static void CopyToSpawned(Component owner, GameObject spawned)
    {
        if (owner == null || spawned == null)
            return;
        SkillCastVisualTag tag = owner.GetComponentInParent<SkillCastVisualTag>(true);
        if (tag == null)
            tag = owner.GetComponentInChildren<SkillCastVisualTag>(true);
        if (tag != null && tag.Generation != 0)
        {
            StampTree(spawned, tag.CasterObjectId, tag.Generation);
            return;
        }
        if (s_startingGeneration != 0)
            StampTree(spawned, s_startingCaster, s_startingGeneration);
    }

    /// <summary>The cast generation carried by <paramref name="go"/> (itself or an ancestor) for <paramref name="casterObjectId"/>; 0 when none.</summary>
    public static ulong GenerationOf(GameObject go, int casterObjectId)
    {
        if (go == null)
            return 0;
        SkillCastVisualTag tag = go.GetComponentInParent<SkillCastVisualTag>(true);
        if (tag == null || tag.Generation == 0)
            return 0;
        if (casterObjectId > 0 && tag.CasterObjectId != casterObjectId)
            return 0;
        return tag.Generation;
    }

    /// <summary>True when <paramref name="go"/> carries this caster's pipeline cast generation.</summary>
    public static bool BelongsToCast(GameObject go, int casterObjectId, ulong generation)
    {
        if (go == null || casterObjectId <= 0 || generation == 0)
            return false;
        return GenerationOf(go, casterObjectId) == generation;
    }

    /// <summary>
    /// Stamped on this object or active <see cref="BeginStarting"/> cast. Otherwise logs once per object name and returns false.
    /// </summary>
    public static bool TryRequireForPlayback(GameObject go, out int casterObjectId, out ulong generation)
    {
        if (TryGetCast(go, out casterObjectId, out generation))
            return true;
        if (TryPeekStarting(out casterObjectId, out generation))
            return true;
        LogMissingTagOnce(go);
        casterObjectId = 0;
        generation = 0;
        return false;
    }

    public static void LogMissingTagOnce(GameObject go)
    {
        string key = go != null ? go.name : "(null)";
        if (!s_loggedMissingTag.Add(key))
            return;
        Debug.LogError("[SkillCastVisual] effect missing SkillCastVisualTag go=" + key);
    }
}
