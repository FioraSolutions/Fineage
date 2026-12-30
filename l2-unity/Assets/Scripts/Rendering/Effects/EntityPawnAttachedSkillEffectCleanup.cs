using UnityEngine;

/// <summary>
/// Detaches and destroys skill-cast visuals parented on a pawn skeleton (outliving composite shot parts).
/// Weapon glow, NPC deco, and other non–skill-cast <see cref="BaseEffect"/> children are preserved.
/// Abnormal AVE visuals are torn down via <see cref="Entity.ClearAbnormalState"/> separately.
/// Not used on <see cref="Entity.SetDead"/> — killing blows must leave impact VFX visible until despawn / pool reuse.
/// </summary>
public static class EntityPawnAttachedSkillEffectCleanup
{
    public static void ClearForPawn(Entity entity)
    {
        if (entity == null)
        {
            return;
        }

        if (entity.Identity != null && entity.Identity.Id > 0)
        {
            SkillCastVisualOutlive.EndForCaster(entity.Identity.Id);
        }

        ClearUnderPawn(entity.transform);
    }

    public static void ClearUnderPawn(Transform pawnRoot)
    {
        ClearCastTaggedUnderPawn(pawnRoot, casterObjectId: 0, generation: 0);
    }

    /// <summary>
    /// Removes skill-cast VFX parented on the pawn. When <paramref name="generation"/> is non-zero, only that pipeline cast
    /// (and optional <paramref name="casterObjectId"/>) is removed; otherwise every tagged skill-cast child is cleared.
    /// </summary>
    public static void ClearCastTaggedUnderPawn(Transform pawnRoot, int casterObjectId, ulong generation)
    {
        if (pawnRoot == null)
        {
            return;
        }

        BaseEffect[] effects = pawnRoot.GetComponentsInChildren<BaseEffect>(true);
        for (int i = 0; i < effects.Length; i++)
        {
            BaseEffect effect = effects[i];
            if (effect == null || effect.transform == pawnRoot || !CarriesSkillCastVisualTag(effect.gameObject))
            {
                continue;
            }

            if (generation != 0)
            {
                if (!SkillCastVisualTag.BelongsToCast(effect.gameObject, casterObjectId, generation))
                    continue;
            }

            DestroySkillCastEffect(effect);
        }
    }

    static void DestroySkillCastEffect(BaseEffect effect)
    {
        ParticleEmitterV2.StopAll(effect);
        GameObject go = effect.gameObject;
        if (go == null)
        {
            return;
        }

        go.transform.SetParent(null, false);
        go.SetActive(false);

        if (Application.isPlaying)
        {
            Object.Destroy(go);
        }
        else
        {
            Object.DestroyImmediate(go);
        }
    }

    static bool CarriesSkillCastVisualTag(GameObject go)
    {
        if (go == null)
        {
            return false;
        }

        if (go.GetComponent<SkillCastVisualTag>() != null)
        {
            return true;
        }

        return SkillCastVisualTag.GenerationOf(go, 0) != 0;
    }
}