using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// After walk-mesh snap places the pawn root at the floor, align the visible rig to that root by offsetting visual
/// children — never the authoritative pawn root / server position. Humanoids: lowest foot bone on the root plane.
/// Structure NPCs: lowest body mesh on the root plane (FallbackCreate.FitVisualHeight pattern).
/// </summary>
public static class NpcSpawnVisualGrounding
{
    const float LargeOffsetLogThresholdMeters = 2f;

    public static bool TryApply(GameObject go, out float offsetMeters)
    {
        offsetMeters = 0f;
        if (go == null)
            return false;

        RestoreVisualBaselines(go.transform);

        if (!TryComputeRequiredWorldOffset(go.transform, out float worldYOffset))
            return false;

        if (worldYOffset > LargeOffsetLogThresholdMeters)
        {
            Debug.LogError(
                "[NpcSpawnVisualGrounding] npc root '"
                + go.name
                + "' needs visual offset "
                + worldYOffset.ToString("F3")
                + " m; mesh pivot or import is wrong");
        }

        ApplyVisualWorldOffset(go.transform, worldYOffset);
        offsetMeters = worldYOffset;
        return true;
    }

    static bool TryComputeRequiredWorldOffset(Transform root, out float worldYOffset)
    {
        worldYOffset = 0f;
        float clearance = float.PositiveInfinity;
        bool have = false;

        if (TryMeasureSpawnFootClearance(root, out float footClearance))
        {
            clearance = footClearance;
            have = true;
        }

        // When foot bones sit above the visible sole (bind pose / bad rig), mesh bounds still hang below the root.
        if (TryMeasureRendererBottomClearance(root, out float bottomClearance)
            && (!have || bottomClearance < clearance))
        {
            clearance = bottomClearance;
            have = true;
        }

        if (!have)
            return false;

        return TryWorldOffsetForClearance(clearance, out worldYOffset);
    }

    /// <summary>
    /// Foot clearance for spawn grounding: min across the base Wait cycle, not bind pose only (#1846).
    /// </summary>
    static bool TryMeasureSpawnFootClearance(Transform root, out float clearance)
    {
        clearance = 0f;
        if (root == null)
            return false;

        Animator animator = root.GetComponentInChildren<Animator>(true);
        AnimationClip wait = ResolveNpcBaseWaitClip(animator);
        bool animatorWasEnabled = animator != null && animator.enabled;
        if (animator != null)
            animator.enabled = false;

        bool measured;
        try
        {
            if (wait != null
                && PawnPlacement.TryMeasureLowestFootClearanceDuringClip(
                    root.gameObject, wait, 8, out float lowest))
            {
                clearance = lowest;
                measured = true;
            }
            else
                measured = PawnPlacement.TryMeasureFootClearance(root, out clearance);
        }
        finally
        {
            if (animator != null)
            {
                animator.enabled = animatorWasEnabled;
                if (animatorWasEnabled && wait != null)
                {
                    int waitHash = Animator.StringToHash("wait");
                    if (animator.HasState(0, waitHash))
                    {
                        animator.Play(waitHash, 0, 0f);
                        animator.Update(0f);
                    }
                }
            }
        }

        return measured;
    }

    static AnimationClip ResolveNpcBaseWaitClip(Animator animator)
    {
        if (animator == null)
            return null;
        var ov = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (ov == null)
            return null;

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        ov.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            AnimationClip slot = pairs[i].Key;
            if (slot == null)
                continue;
            if (!LocomotionGait.SameLocomotionTake(slot.name, "wait")
                && !LocomotionGait.SameLocomotionTake(slot.name, "wait_Hand"))
                continue;
            AnimationClip clip = pairs[i].Value ?? slot;
            if (clip != null)
                return clip;
        }

        return null;
    }

    static bool TryWorldOffsetForClearance(float clearance, out float worldYOffset)
    {
        worldYOffset = 0f;
        if (clearance >= PawnFeetProfile.MinFootBoneClearanceMeters)
            return false;

        worldYOffset = -clearance;
        return worldYOffset > 0.0005f;
    }

    static void RestoreVisualBaselines(Transform root)
    {
        NpcVisualGroundOffsetBaseline[] baselines =
            root.GetComponentsInChildren<NpcVisualGroundOffsetBaseline>(true);
        for (int i = 0; i < baselines.Length; i++)
            baselines[i].Restore();
    }

    static void ApplyVisualWorldOffset(Transform root, float worldYOffset)
    {
        Transform rig = ResolveVisualRigTransform(root);
        if (rig == root)
        {
            // Structure NPCs (e.g. broadcasting tower): mesh/animator live on the pawn root — offset every visual child.
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (IsClickAreaTransform(child))
                    continue;
                ApplyWorldYOffsetToTransform(child, worldYOffset);
            }
        }
        else
        {
            ApplyWorldYOffsetToTransform(rig, worldYOffset);
        }
    }

    static void ApplyWorldYOffsetToTransform(Transform target, float worldYOffset)
    {
        float parentScaleY = target.parent != null ? target.parent.lossyScale.y : 1f;
        if (parentScaleY <= 0.0001f)
            parentScaleY = 1f;
        float localYOffset = worldYOffset / parentScaleY;
        GetOrAddBaseline(target).ApplyOffset(localYOffset);
    }

    static NpcVisualGroundOffsetBaseline GetOrAddBaseline(Transform rig)
    {
        NpcVisualGroundOffsetBaseline baseline = rig.GetComponent<NpcVisualGroundOffsetBaseline>();
        if (baseline == null)
            baseline = rig.gameObject.AddComponent<NpcVisualGroundOffsetBaseline>();
        return baseline;
    }

    static Transform ResolveVisualRigTransform(Transform pawnRoot)
    {
        Animator animator = pawnRoot.GetComponent<Animator>();
        if (animator == null)
            animator = pawnRoot.GetComponentInChildren<Animator>(true);

        if (animator != null)
        {
            // Pawn root is also the anim/mesh root (structure imports): shift visual children, not one arbitrary sibling.
            if (animator.transform == pawnRoot)
                return pawnRoot;
            return animator.transform;
        }

        return pawnRoot;
    }

    static bool IsClickAreaTransform(Transform t)
    {
        return t != null
            && t.name.IndexOf("click_area", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsExcludedRenderer(Renderer r)
    {
        if (r == null || !r.enabled)
            return true;
        if (L2ActorMeshPolicy.IsSkeletonPlaceholder(r.name))
            return true;
        if (r is SkinnedMeshRenderer smr && L2ActorMeshPolicy.IsAlphaOverlayRenderer(smr))
            return true;
        if (IsUnderClickArea(r.transform))
            return true;
        return false;
    }

    static bool IsUnderClickArea(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            if (IsClickAreaTransform(p))
                return true;
        }

        return false;
    }

    /// <summary>Lowest enabled body renderer bottom relative to the pawn root (negative = mesh hangs below the root).</summary>
    public static bool TryMeasureRendererBottomClearance(Transform root, out float clearance)
    {
        clearance = 0f;
        if (root == null)
            return false;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return false;

        float rootY = root.position.y;
        float lowestBottom = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (IsExcludedRenderer(r))
                continue;

            float bottom = r.bounds.min.y;
            if (!found || bottom < lowestBottom)
            {
                lowestBottom = bottom;
                found = true;
            }
        }

        if (!found)
            return false;
        clearance = lowestBottom - rootY;
        return true;
    }

    /// <summary>
    /// Reapply active visual grounding offsets after an animation sample (same path as LateUpdate).
    /// </summary>
    public static void ReapplyAfterAnimation(GameObject go)
    {
        if (go == null)
            return;
        NpcVisualGroundOffsetBaseline[] baselines =
            go.GetComponentsInChildren<NpcVisualGroundOffsetBaseline>(true);
        for (int i = 0; i < baselines.Length; i++)
            baselines[i].ReapplyAfterAnimation();
    }

    /// <summary>
    /// Persists prefab-local rig position so pooled NPCs restore before each spawn offset, and
    /// reapplies the vertical grounding offset in LateUpdate after the root Animator evaluates clip
    /// position curves (e.g. *.ao m_PositionCurves = (0,0,0) in Wait/death clips, #2610/#2626).
    /// </summary>
    sealed class NpcVisualGroundOffsetBaseline : MonoBehaviour
    {
        Vector3 _baselineLocalPosition;
        Vector3 _lastAppliedLocalPosition;
        float _localYOffset;
        bool _captured;
        bool _hasOffset;
        bool _hasLastApplied;

        public void Restore()
        {
            _localYOffset = 0f;
            _hasOffset = false;
            _hasLastApplied = false;
            enabled = false;
            if (!_captured)
                return;
            transform.localPosition = _baselineLocalPosition;
        }

        public void ApplyOffset(float localYOffset)
        {
            if (!_captured)
            {
                _baselineLocalPosition = transform.localPosition;
                _captured = true;
            }

            _localYOffset = localYOffset;
            _hasOffset = Mathf.Abs(localYOffset) > 0.00001f;
            Vector3 target = _baselineLocalPosition + new Vector3(0f, localYOffset, 0f);
            transform.localPosition = target;
            _lastAppliedLocalPosition = target;
            _hasLastApplied = _hasOffset;
            enabled = _hasOffset;
        }

        public void ReapplyAfterAnimation()
        {
            if (!_hasOffset)
                return;

            Vector3 current = transform.localPosition;
            // Static (non-animated) children keep _lastAppliedLocalPosition across frames — skip to avoid drift.
            // Animator-driven children (e.g. *.ao with constant (0,0,0) position curves) are reset before LateUpdate,
            // so current differs from _lastAppliedLocalPosition and receives _localYOffset on top of the animated pose.
            if (_hasLastApplied && (current - _lastAppliedLocalPosition).sqrMagnitude <= 1e-10f)
                return;

            current.y += _localYOffset;
            transform.localPosition = current;
            _lastAppliedLocalPosition = current;
            _hasLastApplied = true;
        }

        void LateUpdate()
        {
            ReapplyAfterAnimation();
        }
    }
}