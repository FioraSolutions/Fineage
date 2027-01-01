using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Wait-pose body mesh bounds in pawn root local space for client pick volumes (#3017).
/// Gameplay collision cylinders are unchanged; only <c>click_area</c> uses these bounds.
/// </summary>
public static class NpcPickVolumeBounds
{
    public const int DefaultWaitSamples = 8;
    public const int DefaultDeathSamples = 4;

    /// <summary>Minimum corpse pick height (meters) so flat bodies stay clickable (#3048).</summary>
    public const float CorpsePickMinHeightMeters = 0.35f;

    static readonly Vector3 HiddenMeasurePosition = new Vector3(0f, -5000f, 0f);

    static readonly Dictionary<string, Bounds> WaitBodyBoundsCache = new Dictionary<string, Bounds>(StringComparer.Ordinal);
    static readonly Dictionary<string, Bounds> DeathBodyBoundsCache = new Dictionary<string, Bounds>(StringComparer.Ordinal);
    static readonly HashSet<string> DeathClipMissingLogged = new HashSet<string>(StringComparer.Ordinal);

    public static void ClearForTests()
    {
        WaitBodyBoundsCache.Clear();
        DeathBodyBoundsCache.Clear();
        DeathClipMissingLogged.Clear();
        NpcPickVolumeDistortedRigs.ResetLoggedMeshKeys();
    }

    public static string BuildCacheKey(GameObject pawnRoot, Npcgrp npcgrp)
    {
        string model = npcgrp != null && !string.IsNullOrEmpty(npcgrp.Mesh)
            ? npcgrp.Mesh
            : pawnRoot != null ? pawnRoot.name : "<null>";
        float scale = pawnRoot != null ? pawnRoot.transform.localScale.x : 1f;
        return model + "@" + scale.ToString("F5", CultureInfo.InvariantCulture);
    }

    public static Bounds RetailCylinderBoundsLocal(float radiusMeters, float halfHeightMeters)
    {
        var bounds = new Bounds(
            new Vector3(0f, halfHeightMeters, 0f),
            new Vector3(radiusMeters * 2f, halfHeightMeters * 2f, radiusMeters * 2f));
        return bounds;
    }

    public static float GetUniformDrawScale(GameObject pawnRoot) =>
        UniformDrawScale(pawnRoot != null ? pawnRoot.transform : null);

    /// <summary>
    /// Union of retail cylinder and cached Wait-pose body bounds (local root space).
    /// Cylinder and mesh extents are scaled by uniform pawn draw scale so <c>BoxCollider.size</c>
    /// grows with <see cref="Transform.localScale"/> while cache keys stay per-scale (#3017).
    /// </summary>
    public static Bounds ComputePickBoundsLocal(
        GameObject pawnRoot,
        int npcId,
        Npcgrp npcgrp,
        float radiusMeters,
        float halfHeightMeters,
        out bool usedWaitBody)
    {
        float drawScale = UniformDrawScale(pawnRoot != null ? pawnRoot.transform : null);
        Bounds pick = RetailCylinderBoundsLocal(
            radiusMeters * drawScale,
            halfHeightMeters * drawScale);
        usedWaitBody = false;
        if (TryGetWaitPoseBodyBoundsLocal(pawnRoot, npcId, npcgrp, out Bounds body))
        {
            pick.Encapsulate(ScaleBoundsUniform(body, drawScale));
            usedWaitBody = true;
        }

        return pick;
    }

    /// <summary>Corpse pick bounds in pawn-root local space (#3048): death-pose body on a hidden probe, min height, XZ footprint.</summary>
    public static Bounds ComputeCorpsePickBoundsLocal(
        GameObject pawnRoot,
        int npcId,
        Npcgrp npcgrp,
        float radiusMeters,
        float halfHeightMeters,
        out bool usedDeathBody)
    {
        usedDeathBody = false;
        Bounds corpse;
        if (TryGetDeathPoseBodyBoundsLocal(pawnRoot, npcId, npcgrp, out Bounds deathBody))
        {
            corpse = deathBody;
            usedDeathBody = true;
        }
        else
            corpse = RetailCorpseFallbackBoundsLocal(radiusMeters);

        EnsureCorpseClickability(ref corpse, radiusMeters);
        CapCorpseHeightVersusRetail(ref corpse, halfHeightMeters);
        return corpse;
    }

    static Bounds RetailCorpseFallbackBoundsLocal(float radiusMeters)
    {
        float h = CorpsePickMinHeightMeters;
        return new Bounds(
            new Vector3(0f, h * 0.5f, 0f),
            new Vector3(radiusMeters * 2f, h, radiusMeters * 2f));
    }

    static void EnsureCorpseClickability(ref Bounds local, float radiusMeters)
    {
        Vector3 min = local.min;
        Vector3 max = local.max;
        if (max.y - min.y < CorpsePickMinHeightMeters)
            max.y = min.y + CorpsePickMinHeightMeters;

        float minXZ = radiusMeters * 2f;
        float sizeX = max.x - min.x;
        float sizeZ = max.z - min.z;
        if (sizeX < minXZ)
        {
            float pad = (minXZ - sizeX) * 0.5f;
            min.x -= pad;
            max.x += pad;
        }

        if (sizeZ < minXZ)
        {
            float pad = (minXZ - sizeZ) * 0.5f;
            min.z -= pad;
            max.z += pad;
        }

        local.SetMinMax(min, max);
    }

    /// <summary>Living pick is ~retail cylinder (+ Wait body); corpse must stay shorter (#3048).</summary>
    static void CapCorpseHeightVersusRetail(ref Bounds local, float halfHeightMeters)
    {
        float retailFull = Mathf.Max(halfHeightMeters * 2f, 0.001f);
        float maxH = retailFull * 0.6f;
        if (maxH < CorpsePickMinHeightMeters)
            return;
        if (local.size.y <= maxH + 0.0001f)
            return;

        float minY = local.min.y;
        float maxY = minY + maxH;
        local.SetMinMax(new Vector3(local.min.x, minY, local.min.z), new Vector3(local.max.x, maxY, local.max.z));
    }

    public static string BuildDeathCacheKey(GameObject pawnRoot, Npcgrp npcgrp, string deathClipName)
    {
        return BuildCacheKey(pawnRoot, npcgrp) + "|death=" + (string.IsNullOrEmpty(deathClipName) ? "<none>" : deathClipName);
    }

    public static bool TryGetDeathPoseBodyBoundsLocal(
        GameObject pawnRoot,
        int npcId,
        Npcgrp npcgrp,
        out Bounds localBounds)
    {
        localBounds = default;
        if (pawnRoot == null)
            return false;

        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        AnimationClip death = LocomotionGait.FindClip(animator, MonsterAnim.Death, creatureSlotFamily: true);
        string clipName = death != null ? death.name : null;
        string key = BuildDeathCacheKey(pawnRoot, npcgrp, clipName);
        if (DeathBodyBoundsCache.TryGetValue(key, out localBounds))
            return true;

        if (death == null)
        {
            LogDeathClipMissingOnce(key, npcId, pawnRoot.name);
            return false;
        }

        if (!TryMeasureDeathPoseBodyBoundsOnHiddenCopy(pawnRoot, npcId, death, DefaultDeathSamples, out localBounds))
            return false;

        string meshKey = npcgrp != null ? npcgrp.Mesh : pawnRoot.name;
        if (npcgrp != null
            && npcgrp.CollisionRadius > 0f
            && npcgrp.CollisionHeight > 0f
            && NpcPickVolumeDistortedRigs.ShouldDiscardMeasuredBodyBounds(
                meshKey, localBounds, npcgrp.CollisionRadius, npcgrp.CollisionHeight, npcId))
            return false;

        DeathBodyBoundsCache[key] = localBounds;
        return true;
    }

    static void LogDeathClipMissingOnce(string cacheKey, int npcId, string modelName)
    {
        if (!DeathClipMissingLogged.Add(cacheKey))
            return;
        Debug.LogError(
            "[NpcPickVolume] npc id=" + npcId + " model=" + modelName
            + ": no Death animation clip, using corpse pick fallback");
    }

    /// <summary>Never samples the visible pawn — uses a disposable hidden instance.</summary>
    public static bool TryMeasureDeathPoseBodyBoundsOnHiddenCopy(
        GameObject visiblePawnRoot,
        int npcId,
        AnimationClip deathClip,
        int deathSamples,
        out Bounds localBounds)
    {
        localBounds = default;
        if (visiblePawnRoot == null || deathClip == null)
            return false;

        GameObject probe = UnityEngine.Object.Instantiate(visiblePawnRoot, HiddenMeasurePosition, Quaternion.identity);
        probe.name = visiblePawnRoot.name + "_pick_probe";
        probe.SetActive(true);
        Animator probeAnimator = probe.GetComponentInChildren<Animator>(true);
        bool probeAnimatorWasEnabled = probeAnimator != null && probeAnimator.enabled;
        if (probeAnimator != null)
            probeAnimator.enabled = false;
        try
        {
            deathClip.SampleAnimation(probe, deathClip.length * MonsterStateDeath.HoldFrom);
            Physics.SyncTransforms();

            Renderer[] bodyRenderers = CollectBodyRenderers(probe);
            if (bodyRenderers.Length == 0)
            {
                Debug.LogError(
                    "[NpcPickVolume] npc id=" + npcId + " model=" + visiblePawnRoot.name
                    + ": no body mesh renderer for Death pick bounds, using corpse pick fallback");
                return false;
            }

            Transform root = probe.transform;
            bool any = false;
            int samples = Mathf.Max(1, deathSamples);
            float holdT = deathClip.length * MonsterStateDeath.HoldNorm;
            for (int i = 0; i <= samples; i++)
            {
                float t = i == samples
                    ? holdT
                    : Mathf.Lerp(deathClip.length * MonsterStateDeath.HoldFrom, holdT, i / (float)samples);
                deathClip.SampleAnimation(probe, t);
                Physics.SyncTransforms();
                for (int r = 0; r < bodyRenderers.Length; r++)
                {
                    Renderer renderer = bodyRenderers[r];
                    if (renderer == null || !renderer.enabled)
                        continue;
                    if (renderer is SkinnedMeshRenderer skinned)
                        EncapsulateSkinnedMeshInRootLocal(ref localBounds, skinned, root, ref any);
                    else
                        EncapsulateWorldBoundsInRootLocal(ref localBounds, renderer.bounds, root, ref any);
                }
            }

            return any;
        }
        finally
        {
            if (probeAnimator != null)
                probeAnimator.enabled = probeAnimatorWasEnabled;
            FineageObjectDestroy.Destroy(probe);
        }
    }

    public static bool TryGetWaitPoseBodyBoundsLocal(
        GameObject pawnRoot,
        int npcId,
        Npcgrp npcgrp,
        out Bounds localBounds)
    {
        localBounds = default;
        if (pawnRoot == null)
            return false;

        string key = BuildCacheKey(pawnRoot, npcgrp);
        if (WaitBodyBoundsCache.TryGetValue(key, out localBounds))
            return true;

        if (!TryMeasureWaitPoseBodyBoundsLocal(pawnRoot, npcId, DefaultWaitSamples, out localBounds))
            return false;

        string meshKey = npcgrp != null ? npcgrp.Mesh : pawnRoot.name;
        if (npcgrp != null
            && npcgrp.CollisionRadius > 0f
            && npcgrp.CollisionHeight > 0f
            && NpcPickVolumeDistortedRigs.ShouldDiscardMeasuredBodyBounds(
                meshKey, localBounds, npcgrp.CollisionRadius, npcgrp.CollisionHeight, npcId))
            return false;

        WaitBodyBoundsCache[key] = localBounds;
        return true;
    }

    public static bool TryMeasureWaitPoseBodyBoundsLocal(
        GameObject pawnRoot,
        int npcId,
        int waitSamples,
        out Bounds localBounds)
    {
        localBounds = default;
        if (pawnRoot == null)
            return false;

        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        AnimationClip wait = ResolveWaitPickClip(animator);
        if (wait == null)
        {
            if (npcId != 0)
            {
                Debug.LogError(
                    "[NpcPickVolume] npc id=" + npcId + " model=" + pawnRoot.name
                    + ": no Wait animation clip, using retail collision cylinder only for pick");
            }

            return false;
        }

        bool animatorWasEnabled = animator != null && animator.enabled;
        if (animator != null)
            animator.enabled = false;

        // After Instantiate, skinned bounds are unreliable until Wait has been sampled once on the pawn root.
        float midT = wait.length * 0.5f;
        wait.SampleAnimation(pawnRoot, midT);
        Physics.SyncTransforms();
        PrimeBodyRenderersForBoundsSampling(pawnRoot);

        Renderer[] bodyRenderers = CollectBodyRenderers(pawnRoot);
        if (bodyRenderers.Length == 0)
        {
            Debug.LogError(
                "[NpcPickVolume] npc id=" + npcId + " model=" + pawnRoot.name
                + ": no body mesh renderer for Wait pick bounds, using retail collision cylinder only");
            return false;
        }

        Transform root = pawnRoot.transform;
        bool any = false;
        int samples = Mathf.Max(1, waitSamples);
        try
        {
        for (int i = 0; i <= samples; i++)
        {
            float t = wait.length * i / samples;
            wait.SampleAnimation(pawnRoot, t);
            Physics.SyncTransforms();
            for (int r = 0; r < bodyRenderers.Length; r++)
            {
                Renderer renderer = bodyRenderers[r];
                if (renderer == null || !renderer.enabled)
                    continue;
                if (renderer is SkinnedMeshRenderer skinned)
                    EncapsulateSkinnedMeshInRootLocal(ref localBounds, skinned, root, ref any);
                else
                    EncapsulateWorldBoundsInRootLocal(ref localBounds, renderer.bounds, root, ref any);
            }
        }
        }
        finally
        {
            if (animator != null)
                animator.enabled = animatorWasEnabled;
        }

        return any;
    }

    /// <summary>Bind-pose body bounds for tests comparing Wait vs T-pose width.</summary>
    public static bool TryMeasureBindPoseBodyBoundsLocal(
        GameObject pawnRoot,
        int npcId,
        out Bounds localBounds)
    {
        localBounds = default;
        if (pawnRoot == null)
            return false;

        Animator animator = pawnRoot.GetComponentInChildren<Animator>(true);
        bool animatorWasEnabled = animator != null && animator.enabled;
        if (animator != null)
        {
            animator.enabled = false;
            animator.Rebind();
            animator.Update(0f);
        }

        Physics.SyncTransforms();
        PrimeBodyRenderersForBoundsSampling(pawnRoot);

        Renderer[] bodyRenderers = CollectBodyRenderers(pawnRoot);
        if (bodyRenderers.Length == 0)
        {
            if (animator != null)
                animator.enabled = animatorWasEnabled;
            return false;
        }

        Transform root = pawnRoot.transform;
        bool any = false;
        try
        {
            for (int r = 0; r < bodyRenderers.Length; r++)
            {
                Renderer renderer = bodyRenderers[r];
                if (renderer == null || !renderer.enabled)
                    continue;
                if (renderer is SkinnedMeshRenderer skinned)
                    EncapsulateSkinnedMeshInRootLocal(ref localBounds, skinned, root, ref any);
                else
                    EncapsulateWorldBoundsInRootLocal(ref localBounds, renderer.bounds, root, ref any);
            }
        }
        finally
        {
            if (animator != null)
                animator.enabled = animatorWasEnabled;
        }

        return any;
    }

    public static void ApplyBoxColliderFromRootLocalBounds(BoxCollider box, Transform clickArea, Bounds rootLocal)
    {
        if (box == null || clickArea == null)
            return;

        // Use click_area localScale only — parent draw scale enlarges world pick via Transform (not by shrinking local size).
        Vector3 div = clickArea.localScale;
        box.center = new Vector3(
            SafeDiv(rootLocal.center.x, div.x),
            SafeDiv(rootLocal.center.y, div.y),
            SafeDiv(rootLocal.center.z, div.z));
        box.size = new Vector3(
            SafeDiv(Mathf.Max(rootLocal.size.x, 0.001f), Mathf.Abs(div.x) < 0.0001f ? 1f : Mathf.Abs(div.x)),
            SafeDiv(Mathf.Max(rootLocal.size.y, 0.001f), Mathf.Abs(div.y) < 0.0001f ? 1f : Mathf.Abs(div.y)),
            SafeDiv(Mathf.Max(rootLocal.size.z, 0.001f), Mathf.Abs(div.z) < 0.0001f ? 1f : Mathf.Abs(div.z)));
    }

    static void PrimeBodyRenderersForBoundsSampling(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return;
        SkinnedMeshRenderer[] skinned = pawnRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skinned.Length; i++)
        {
            if (skinned[i] != null)
                skinned[i].enabled = true;
        }
    }

    public static Renderer[] CollectBodyRenderers(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return Array.Empty<Renderer>();

        var list = new List<Renderer>(8);
        Renderer[] all = pawnRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer renderer = all[i];
            if (renderer == null || !IsBodyPickRenderer(renderer))
                continue;
            list.Add(renderer);
        }

        return list.ToArray();
    }

    public static bool IsBodyPickRenderer(Renderer renderer)
    {
        if (renderer == null)
            return false;
        if (renderer.GetComponentInParent<EntityPickVolumeRoot>(true) != null)
            return false;
        if (renderer is ParticleSystemRenderer)
            return false;
        if (renderer.GetComponent<BaseEffect>() != null)
            return false;
        if (L2ActorMeshPolicy.IsAlphaOverlayRenderer(renderer))
            return false;
        if (renderer is SkinnedMeshRenderer skinned
            && L2ActorMeshPolicy.IsSkeletonPlaceholder(skinned.name))
            return false;

        string name = renderer.gameObject.name;
        if (!string.IsNullOrEmpty(name)
            && name.IndexOf("click_area", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        if (IsLikelyAttachedWeaponOrTargetFx(renderer))
            return false;

        return renderer is SkinnedMeshRenderer
            || renderer is MeshRenderer;
    }

    static bool IsLikelyAttachedWeaponOrTargetFx(Renderer renderer)
    {
        Transform t = renderer.transform;
        for (int depth = 0; t != null && depth < 12; depth++, t = t.parent)
        {
            string n = t.name;
            if (string.IsNullOrEmpty(n))
                continue;
            if (n.IndexOf("target", StringComparison.OrdinalIgnoreCase) >= 0
                && n.IndexOf("marker", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (n.StartsWith("weapon_", StringComparison.OrdinalIgnoreCase))
                return true;
            if (n.IndexOf("_rhand", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("_lhand", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (renderer is MeshRenderer && !(renderer is SkinnedMeshRenderer))
                    return true;
            }
        }

        return false;
    }

    static void EncapsulateSkinnedMeshInRootLocal(
        ref Bounds local,
        SkinnedMeshRenderer skinned,
        Transform root,
        ref bool any)
    {
        if (skinned == null || skinned.sharedMesh == null)
            return;

        Mesh baked = null;
        try
        {
            baked = new Mesh();
            skinned.BakeMesh(baked, true);
            Transform meshRoot = skinned.transform;
            Vector3[] vertices = baked.vertices;
            if (vertices == null || vertices.Length == 0)
            {
                EncapsulateWorldBoundsInRootLocal(ref local, skinned.bounds, root, ref any);
                return;
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 localCorner = root.InverseTransformPoint(meshRoot.TransformPoint(vertices[i]));
                if (!any)
                {
                    local = new Bounds(localCorner, Vector3.zero);
                    any = true;
                }
                else
                {
                    local.Encapsulate(localCorner);
                }
            }
        }
        finally
        {
            DestroyBakedMesh(baked);
        }
    }

    static void DestroyBakedMesh(Mesh baked)
    {
        FineageObjectDestroy.Destroy(baked);
    }

    static void EncapsulateWorldBoundsInRootLocal(
        ref Bounds local,
        Bounds world,
        Transform root,
        ref bool any)
    {
        Vector3 center = world.center;
        Vector3 extents = world.extents;
        for (int xi = -1; xi <= 1; xi += 2)
        {
            for (int yi = -1; yi <= 1; yi += 2)
            {
                for (int zi = -1; zi <= 1; zi += 2)
                {
                    Vector3 corner = center + Vector3.Scale(extents, new Vector3(xi, yi, zi));
                    Vector3 localCorner = root.InverseTransformPoint(corner);
                    if (!any)
                    {
                        local = new Bounds(localCorner, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        local.Encapsulate(localCorner);
                    }
                }
            }
        }
    }

    static float SafeDiv(float value, float scale)
    {
        float s = Mathf.Abs(scale) < 0.0001f ? 1f : scale;
        return value / s;
    }

    static AnimationClip ResolveWaitPickClip(Animator animator)
    {
        if (animator == null)
            return null;

        AnimationClip creature = LocomotionGait.FindClip(animator, MonsterAnim.Wait, creatureSlotFamily: true);
        if (creature != null)
            return creature;

        return NpcWaitClipResolver.ResolveBaseWait(animator);
    }

    static float UniformDrawScale(Transform pawnRoot)
    {
        if (pawnRoot == null)
            return 1f;
        float s = pawnRoot.lossyScale.x;
        return Mathf.Abs(s) < 0.0001f ? 1f : s;
    }

    static Bounds ScaleBoundsUniform(Bounds local, float scale)
    {
        if (Mathf.Abs(scale - 1f) < 0.0001f)
            return local;
        return new Bounds(local.center * scale, local.size * scale);
    }
}