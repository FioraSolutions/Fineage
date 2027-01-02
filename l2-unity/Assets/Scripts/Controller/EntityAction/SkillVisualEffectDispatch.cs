using UnityEngine;

/// <summary>
/// Every physical and magical cast, for players and NPCs, asks <see cref="SkillVisualCatalog"/>.
/// skillgrp desc, otherwise the skill.usk row. Skills with neither play ani_char and sound only.
/// </summary>
public static class SkillVisualEffectDispatch
{
    public static void PlayIfKnown(Entity entity, MagicSkillUseDto magic, AnimationCombo combo = null)
    {
        if (entity == null || magic == null)
            return;

        int targetId = ResolveEffectTargetId(entity, magic);
        MagicCastData cast = WithTarget(entity.GetMagicCastData(), targetId);
        PlayReturning(entity, magic.SkillId, magic.SkillLvl, cast, targetId);
    }

    public static void PlayFromSkill(Entity entity, Skillgrp skill, MagicCastData cast, AnimationCombo combo)
    {
        PlayFromSkillReturning(entity, skill, cast);
    }

    /// <summary>Fail-soft skill VFX for the unified cast visual director; returns the composite root when spawned.</summary>
    public static GameObject PlayFromSkillReturning(Entity entity, Skillgrp skill, MagicCastData cast) =>
        PlayFromSkillReturning(entity, skill, cast, null);

    /// <summary>Production path: optional pipeline cast id stamps the visual root before <see cref="SkillVisualPlayback.Play"/> (#2975).</summary>
    public static GameObject PlayFromSkillReturning(
        Entity entity,
        Skillgrp skill,
        MagicCastData cast,
        SkillCastId? pipelineCastId)
    {
        if (entity == null || skill == null)
            return null;

        int packetTarget = cast != null ? cast.TargetObjectId : 0;
        int targetId = ResolveEffectTargetId(entity, packetTarget, skill);
        return PlayReturning(entity, skill.Id, skill.Level, WithTarget(cast, targetId), targetId, pipelineCastId);
    }

    public static int ResolveEffectTargetId(Entity entity, MagicSkillUseDto magic)
    {
        if (entity == null || entity.Identity == null || magic == null)
            return 0;

        Skillgrp grp = magic.SkillGrp;
        if (grp == null && TablePacketServices.SkillGrps != null)
            grp = TablePacketServices.SkillGrps.GetSkill(magic.SkillId, magic.SkillLvl);
        return ResolveEffectTargetId(entity, magic.TargetId, grp);
    }

    static GameObject PlayReturning(
        Entity entity,
        int skillId,
        int level,
        MagicCastData cast,
        int targetId,
        SkillCastId? pipelineCastId = null)
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = ResolveForCast(catalog, skillId, level);
        SkillVisualRuntime.ReportOfficialFlightGap(catalog, resolution);
        ReportResolutionGaps(catalog, resolution, skillId, level);
        return SkillVisualPlayback.Play(entity, resolution, cast, targetId, pipelineCastId);
    }

    /// <summary>Production cast VFX resolve: data gaps return a resolution and log; they must not abort the cast session.</summary>
    public static SkillVisualResolution ResolveForCast(SkillVisualCatalog catalog, int skillId, int level)
    {
        if (catalog == null)
            catalog = SkillVisualRuntime.Catalog();
        try
        {
            return catalog.Resolve(skillId, level, HasPrefab);
        }
        catch (System.Exception ex)
        {
            UnityEngine.Debug.LogError(
                "[SkillVisual] skillId=" + skillId + " level=" + level +
                " Resolve threw (cast visuals skipped): " + ex.Message);
            var failed = new SkillVisualResolution
            {
                SkillId = skillId,
                Level = level,
                Status = SkillVisualStatus.Unresolved,
                Source = SkillVisualCatalog.SourceTable
            };
            failed.MissingAssets.Add(ex.Message);
            return failed;
        }
    }

    public static void ReportResolutionGaps(SkillVisualCatalog catalog, SkillVisualResolution resolution, int skillId, int level)
    {
        if (catalog == null || resolution == null)
            return;

        if (resolution.Status == SkillVisualStatus.None && catalog.ExpectsAuthoredVisual(skillId))
        {
            Debug.LogError(
                "[SkillVisual] skillId=" + skillId + " level=" + level +
                " resolved Status=None but Interlude expects authored visuals (skillgrp desc or " +
                SkillVisualCatalog.TablePath + " binding visual/unresolved); check catalog and effect-prefabs");
        }

        if (resolution.Status == SkillVisualStatus.Missing && resolution.MissingAssets.Count > 0)
        {
            Debug.LogError(
                "[SkillVisual] skillId=" + skillId + " level=" + level + " visualKey=" +
                (resolution.VisualKey ?? string.Empty) + " missing: " +
                string.Join("; ", resolution.MissingAssets));
        }

        if (resolution.Status == SkillVisualStatus.Unresolved && resolution.MissingAssets.Count > 0)
        {
            Debug.LogError(
                "[SkillVisual] skillId=" + skillId + " level=" + level + " visualKey=" +
                (resolution.VisualKey ?? string.Empty) + " unresolved: " +
                string.Join("; ", resolution.MissingAssets));
        }
    }

    static bool HasPrefab(string assetKey)
    {
        BaseEffect prefab;
        string path;
        return SkillVisualRuntime.TryLoadPrefab(assetKey, out prefab, out path);
    }

    public static int ResolveEffectTargetId(Entity entity, int packetTargetId, Skillgrp grp)
    {
        if (entity == null || entity.Identity == null)
            return 0;

        int casterId = entity.Identity.Id;
        if (packetTargetId == casterId)
            return casterId;
        if (grp != null && grp.CastRange < 0)
            return casterId;
        return packetTargetId;
    }

    static MagicCastData WithTarget(MagicCastData cast, int targetObjectId)
    {
        if (cast == null || targetObjectId <= 0)
            return cast;
        cast.TargetObjectId = targetObjectId;
        return cast;
    }
}
