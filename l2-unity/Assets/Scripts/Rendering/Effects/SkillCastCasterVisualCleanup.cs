using UnityEngine;

/// <summary>
/// Single entry for death, despawn, and pool return: ends detached <see cref="SkillCastVisualOutlive"/> visuals and
/// pawn-tagged cast roots for a caster. Not invoked from <see cref="Entity.SetDead"/> alone so non–skill-cast impact VFX
/// on the corpse stay visible until despawn / pool reuse.
/// </summary>
public static class SkillCastCasterVisualCleanup
{
    public static void EndDetachedCastPresentationForCaster(int casterObjectId, Transform pawnRoot = null)
    {
        if (casterObjectId <= 0)
        {
            return;
        }

        SkillCastVisualOutlive.EndForCaster(casterObjectId);
        if (pawnRoot != null)
        {
            EntityPawnAttachedSkillEffectCleanup.ClearCastTaggedUnderPawn(pawnRoot, casterObjectId, generation: 0);
        }
    }
}