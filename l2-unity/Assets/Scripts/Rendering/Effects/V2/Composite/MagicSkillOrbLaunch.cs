using System;
using UnityEngine;

/// <summary>
/// Wall-clock orb launch tied to SkillCastSound RELEASE (known-good timer).
/// Composite AnimationShoot / CastClip often never reach V2 shoot subscribers.
/// </summary>
public static class MagicSkillOrbLaunch
{
    public static void ForceAtRelease(Entity caster, int skillId, ulong castGeneration)
    {
        if (caster == null)
            throw new ArgumentNullException(nameof(caster), "[ShotOrb] RELEASE force without a caster skill=" + skillId);

        int casterObjectId = caster.Identity != null ? caster.Identity.Id : 0;
        if (castGeneration == 0 || casterObjectId <= 0)
        {
            Debug.LogError(
                "[ShotOrb] RELEASE force missing cast attribution skill=" + skillId +
                " caster=" + caster.name + " castGen=" + castGeneration + " casterId=" + casterObjectId);
            return;
        }

        CompositeEffectV2[] composites =
            caster.GetComponentsInChildren<CompositeEffectV2>(true);
        int forced = 0;
        int skippedOtherCast = 0;
        int skippedUntagged = 0;
        for (int i = 0; i < composites.Length; i++)
        {
            CompositeEffectV2 composite = composites[i];
            if (composite == null)
            {
                continue;
            }

            if (!SkillCastVisualTag.TryGetCast(composite.gameObject, out int tagCaster, out ulong tagGeneration))
            {
                SkillCastVisualTag.LogMissingTagOnce(composite.gameObject);
                skippedUntagged++;
                continue;
            }

            if (tagCaster != casterObjectId || tagGeneration != castGeneration)
            {
                skippedOtherCast++;
                continue;
            }

            composite.ForceShootNow("sfx-release");
            forced++;
        }

        ShotOrbDebug.Log(
            "[ShotOrb] RELEASE force skill=" + skillId +
            " caster=" + caster.name +
            " castGen=" + castGeneration +
            " composites=" + composites.Length +
            " forced=" + forced +
            " skippedOtherCast=" + skippedOtherCast +
            " skippedUntagged=" + skippedUntagged);
    }
}
