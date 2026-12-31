using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Prepares a pawn body for corpse alpha fade after it has left the world registry (#3116).
/// </summary>
public static class CorpseFadeDespawnPrep
{
    public static void Prepare(Entity entity, List<Renderer> effectRecoveredOut)
    {
        if (entity == null)
        {
            return;
        }

        Transform root = entity.transform;
        int objectId = entity.Identity != null ? entity.Identity.Id : 0;

        entity.ClearAbnormalState();
        EntityPawnAttachedSkillEffectCleanup.ClearForPawn(entity);
        if (objectId > 0)
        {
            SkillCastVisualOutlive.EndForCaster(objectId);
        }

        PawnCrowdDrawVisibility.ReleaseCrowdDrawOverrides(root);
        RecoverEffectDisabledBodyRenderers(root, effectRecoveredOut);
    }

    static void RecoverEffectDisabledBodyRenderers(Transform root, List<Renderer> recovered)
    {
        if (root == null)
        {
            return;
        }

        Renderer[] found = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < found.Length; i++)
        {
            Renderer renderer = found[i];
            if (renderer == null || renderer.enabled)
            {
                continue;
            }

            if (!IsRecoverableEffectDisabledBody(renderer))
            {
                continue;
            }

            renderer.enabled = true;
            if (recovered != null)
            {
                recovered.Add(renderer);
            }
        }
    }

    /// <summary>
    /// Body meshes an effect may have turned off — not equipment LOD, overlays, skeleton placeholders, or pick volumes.
    /// </summary>
    public static bool IsRecoverableEffectDisabledBody(Renderer renderer)
    {
        if (renderer == null)
        {
            return false;
        }

        if (PawnCrowdDrawVisibility.IsExcludedFromCrowdDraw(renderer))
        {
            return false;
        }

        if (L2ActorMeshPolicy.IsAlphaOverlayRenderer(renderer))
        {
            return false;
        }

        if (renderer is SkinnedMeshRenderer skinned
            && L2ActorMeshPolicy.IsSkeletonPlaceholder(skinned.name))
        {
            return false;
        }

        if (renderer.gameObject.name.IndexOf("click_area", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        return renderer is SkinnedMeshRenderer || renderer is MeshRenderer;
    }
}