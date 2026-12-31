using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// PR 4: AimPoint, projectile impact orientation, fail-soft skill visuals, and cast visual director lifecycle.
/// </summary>
public sealed class UnifiedSkillCastPipelineVisualsEditModeTests
{
    const int ObjectId = 940001;
    const int OtherTarget = 940002;
    const int WindStrike = 1177;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [Test]
    public void AimPoint_uses_collision_centre_without_height_multiplier()
    {
        var targetGo = new GameObject("target");
        var entity = targetGo.AddComponent<UserEntity>();
        entity.Appearance = new Appearance { CollisionHeight = 24f };
        float centre = L2NameplateAnchor.CollisionHeightToUnityMeters(24f);
        Vector3 attacker = Vector3.zero;
        Vector3 aim = VectorWorldUtils.ResolveAimPoint(attacker, targetGo.transform);
        Assert.AreEqual(centre, aim.y, 1e-5f, "aim must sit at capsule centre, not ×1.25");
        Assert.Greater(Mathf.Abs(aim.y - centre * 1.25f), 0.01f, "must not apply legacy 1.25f overshoot");
        UnityEngine.Object.DestroyImmediate(targetGo);
    }

    [Test]
    public void ResolveImpactDirection_prefers_projectile_flight_vector()
    {
        Vector3 dir = VectorWorldUtils.ResolveImpactDirection(
            new Vector3(0f, 1f, 0f),
            new Vector3(10f, 1f, 5f),
            Vector3.zero,
            new Vector3(10f, 0f, 0f),
            new Vector3(2f, 0f, 1f));
        Assert.AreEqual(new Vector3(2f, 0f, 1f).normalized, dir);
    }

    [Test]
    public void ResolveImpactDirection_zero_flight_falls_back_to_caster_to_target()
    {
        Vector3 dir = VectorWorldUtils.ResolveImpactDirection(
            Vector3.zero,
            new Vector3(5f, 0f, 0f),
            Vector3.zero,
            new Vector3(8f, 0f, 0f),
            Vector3.zero);
        Assert.AreEqual(Vector3.right, dir);
    }

    [Test]
    public void ResolveImpactDirection_coincident_positions_use_forward()
    {
        Vector3 p = new Vector3(3f, 0f, 2f);
        Vector3 dir = VectorWorldUtils.ResolveImpactDirection(p, p, p, p, Vector3.zero);
        Assert.AreEqual(Vector3.forward, dir);
    }

    [Test]
    public void HitManager_projectile_effect_hit_uses_flight_direction_when_present()
    {
        var hitsGo = new GameObject("hit-mgr");
        var hits = hitsGo.AddComponent<HitManager>();
        var projectile = new GameObject("orb");
        Vector3 flight = new Vector3(0f, 0f, 4f);
        bool ok = hits.TryResolveProjectileEffectHit(
            projectile,
            new Vector3(0f, 1f, 8f),
            flight,
            ObjectId,
            _ => true,
            out _,
            out Vector3 resolvedDir);
        Assert.IsTrue(ok);
        Assert.AreEqual(flight.normalized, resolvedDir);
        UnityEngine.Object.DestroyImmediate(hitsGo);
        UnityEngine.Object.DestroyImmediate(projectile);
    }

    [Test]
    public void LogMissingPrefabOnce_emits_single_error_per_skill_asset()
    {
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisualDirector\\].*prefab=unit_test_missing_key"));
        SkillVisualPlayback.LogMissingPrefabOnce(WindStrike, 1, "unit_test_missing_key", "EditMode sentinel");
        SkillVisualPlayback.LogMissingPrefabOnce(WindStrike, 1, "unit_test_missing_key", "second call must not log");
    }

    [Test]
    public void Skill_visual_missing_catalog_asset_does_not_throw()
    {
        SkillVisualResolution resolution = EditModeSyntheticSkillVisual.ResolveInventedMissingCatalog(1, _ => false);
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillVisualDirector\\]|\\[SkillVisual\\].*missing"));
        LogAssert.Expect(LogType.Error, new Regex(
            "\\[SkillVisual\\] skillId=" + EditModeSyntheticSkillVisual.InventedMissingSkillId + ".*EffectManager is missing"));
        var caster = StubEntity(ObjectId);
        Assert.DoesNotThrow(() => SkillVisualPlayback.Play(caster, resolution, null, 0));
        UnityEngine.Object.DestroyImmediate(caster.gameObject);
    }

    [Test]
    public void Skill_visual_spawn_on_target_without_entity_logs_exact_error()
    {
        SkillVisualResolution resolution = EditModeSyntheticSkillVisual.ResolveSpawnOnTargetCatalog(1, _ => true);
        var caster = StubEntity(ObjectId);
        const int missingTargetId = 0;
        LogAssert.Expect(
            LogType.Error,
            EditModeSyntheticSkillVisual.ExpectedMissingTargetLog(
                resolution,
                EditModeSyntheticSkillVisual.SpawnOnTargetEffect,
                "explosion",
                missingTargetId));
        Assert.IsFalse(
            SkillVisualPlayback.TryBuildParts(caster, resolution, missingTargetId, out _),
            "target parts are skipped when the world has no entity");
        UnityEngine.Object.DestroyImmediate(caster.gameObject);
    }

    [Test]
    public void Production_visual_director_end_cast_invokes_projectile_stop_for_caster()
    {
        string source = System.IO.File.ReadAllText(
            Application.dataPath + "/Scripts/Service/NewSkillService/ExecutionPlan/SkillCastProductionVisualDirector.cs");
        // Projectiles are scoped by cast: ending one cast never stops another cast's in-flight projectile.
        StringAssert.DoesNotContain("StopAllProjectilesForAttacker", source);
        StringAssert.Contains("SkillVisualEffectDispatch.PlayFromSkillReturning", source);
    }

    [Test]
    public void Cast_executor_applies_timing_before_pipeline_visual_session()
    {
        string source = System.IO.File.ReadAllText(
            Application.dataPath + "/Scripts/Service/NewSkillService/SkillExecutor.Helpers.cs");
        int timing = source.IndexOf("ApplyCastTiming", StringComparison.Ordinal);
        int pipeline = source.IndexOf("OnCastPlanned", StringComparison.Ordinal);
        Assert.Greater(timing, 0);
        Assert.Greater(pipeline, 0);
        Assert.Less(timing, pipeline, "MagicCastData must be filled before ISkillVisualDirector.BeginCast");
        StringAssert.DoesNotContain("PlayFromSkill(entity, skill", source);
    }

    static Entity StubEntity(int objectId)
    {
        var go = new GameObject("stub-" + objectId);
        var entity = go.AddComponent<UserEntity>();
        entity.Identity = new EntityIdentity { Id = objectId };
        return entity;
    }
}