using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #3050 group B: index-mapped NSkillProjectile preshot (<c>s_u003_d</c> → <c>s_u003_d_v&lt;visualId&gt;_composite</c>).
/// </summary>
public sealed class MobSkillUnresolvedVfx3050GroupBEditModeTests
{
    const float Dt = 1f / 60f;
    const int CasterId = 930305040;

    static readonly (int SkillId, string CompositeKey)[] FixedGroupB =
    {
        (4040, "s_u003_d_v56_composite"),
        (4120, "s_u003_d_v56_composite"),
        (4207, "s_u003_d_v56_composite"),
        (4208, "s_u003_d_v101_composite"),
        (4754, "s_u003_d_v56_composite"),
        (4755, "s_u003_d_v56_composite"),
        (4756, "s_u003_d_v56_composite"),
        (4757, "s_u003_d_v56_composite"),
        (4760, "s_u003_d_v101_composite"),
        (4761, "s_u003_d_v101_composite"),
        (5046, "s_u003_d_v56_composite"),
    };

    static readonly int[] StillAllowlisted = { 4766, 4771 };

    static readonly FieldInfo SpawnedField =
        typeof(CompositeEffectV2).GetField("_spawned", BindingFlags.Instance | BindingFlags.NonPublic);

    EffectManager _effects;
    GameObject _fxGo;
    GameObject _casterGo;
    PlayerEntity _caster;

    [SetUp]
    public void SetUp()
    {
        _casterGo = new GameObject("groupb-caster");
        _caster = _casterGo.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = CasterId };

        _fxGo = new GameObject("groupb-effects");
        _fxGo.SetActive(false);
        _effects = _fxGo.AddComponent<EffectManager>();
        _effects.database = AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(_effects.database, "GlobalEffect.asset");
        _fxGo.SetActive(true);
        ServicePacketServices.Bind(effects: _effects);
    }

    [TearDown]
    public void TearDown()
    {
        ServicePacketServices.Bind(effects: null);
        if (_fxGo != null)
            UnityEngine.Object.DestroyImmediate(_fxGo);
        if (_casterGo != null)
            UnityEngine.Object.DestroyImmediate(_casterGo);
    }

    [TestCaseSource(nameof(FixedGroupBCases))]
    public void Mob_group_B_skill_maps_preshot_to_versioned_composite_and_is_ready(int skillId, string compositeKey)
    {
        SkillVisualResolution resolution = Resolve(skillId);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status, "skill " + skillId);
        SkillVisualAction preshot = FindNSkillProjectilePreshot(resolution);
        Assert.NotNull(preshot, "skill " + skillId + " preshot row");
        Assert.AreEqual(compositeKey, preshot.AssetKey);
        Assert.IsTrue(preshot.AssetPresent);
        Assert.IsTrue(SkillVisualRuntime.TryLoadPrefab(preshot.AssetKey, out _, out _));
    }

    [UnityTest]
    public IEnumerator Mob_group_B_preshot_composite_starts_visible_and_ends()
    {
        foreach ((int skillId, string compositeKey) in FixedGroupB)
        {
            yield return PreshotLifecycleForSkill(skillId, compositeKey);
        }
    }

    [Test]
    public void Skills_4766_and_4771_stay_on_allowlist_without_versioned_composite_folder()
    {
        foreach (int skillId in StillAllowlisted)
        {
            SkillVisualResolution resolution =
                SkillVisualRuntime.Catalog().Resolve(skillId, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);
            Assert.AreEqual(SkillVisualStatus.Missing, resolution.Status, "skill " + skillId);
            Assert.Contains(SkillVisualCatalog.NSkillProjectileBareAssetKey, resolution.MissingAssets);
            SkillVisualAction preshot = FindNSkillProjectilePreshot(resolution);
            Assert.NotNull(preshot);
            Assert.AreEqual(SkillVisualCatalog.NSkillProjectileBareAssetKey, preshot.AssetKey);
            Assert.IsFalse(preshot.AssetPresent);
        }
    }

    static IEnumerable<TestCaseData> FixedGroupBCases()
    {
        for (int i = 0; i < FixedGroupB.Length; i++)
        {
            (int skillId, string compositeKey) = FixedGroupB[i];
            yield return new TestCaseData(skillId, compositeKey).SetName("Skill_" + skillId);
        }
    }

    static SkillVisualResolution Resolve(int skillId) =>
        SkillVisualRuntime.Catalog().Resolve(skillId, 1, MobSkillUnresolvedVfx3050EditModeTests.HasPrefab);

    static SkillVisualAction FindNSkillProjectilePreshot(SkillVisualResolution resolution)
    {
        for (int i = 0; i < resolution.Actions.Count; i++)
        {
            SkillVisualAction action = resolution.Actions[i];
            if (string.Equals(action.Phase, "preshot", System.StringComparison.Ordinal) &&
                string.Equals(action.EffectClass, SkillVisualCatalog.NSkillProjectileBareAssetKey,
                    System.StringComparison.OrdinalIgnoreCase))
                return action;
        }

        return null;
    }

    IEnumerator PreshotLifecycleForSkill(int skillId, string compositeKey)
    {
        SkillVisualResolution resolution = Resolve(skillId);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(_caster, resolution, 0, out CompositePart[] parts),
            "skill " + skillId + " must build parts");
        CompositePart preshotPart = FindPart(parts, compositeKey);
        Assert.NotNull(preshotPart, "skill " + skillId + " composite part");

        var root = new GameObject("skill-visual-" + skillId + "-groupb");
        try
        {
            ulong generation = 1;
            SkillCastVisualTag.Stamp(root, CasterId, generation);
            CompositeEffectV2 composite = root.AddComponent<CompositeEffectV2>();
            composite.AssignResolvedParts(parts);

            var settings = ScriptableObject.CreateInstance<EffectParticle>();
            settings.defaultLifeTime = 2f;
            settings.hideTime = 0.25f;
            var cast = new MagicCastData();
            cast.HitTime = 0.4f;
            cast.SkillId = skillId;

            SkillCastVisualTag.BeginStarting(CasterId, generation);
            try
            {
                _effects.PlayResolvedVisual(composite, settings, cast, _caster.transform);
            }
            finally
            {
                SkillCastVisualTag.EndStarting();
                SkillCastVisualTag.StampTree(root, CasterId, generation);
            }

            int spawnedPeak = 0;
            bool started = false;
            for (int tick = 0; tick < 90; tick++)
            {
                float now = Time.realtimeSinceStartup + tick * Dt;
                TickCompositeGroups(root, now);
                int spawned = SpawnedPartCount(composite);
                spawnedPeak = Mathf.Max(spawnedPeak, spawned);
                if (spawned > 0)
                    started = true;
                yield return null;
            }

            Assert.IsTrue(started, "skill " + skillId + " preshot must spawn visible parts");
            Assert.Greater(spawnedPeak, 0);

            for (int tick = 0; tick < 180; tick++)
            {
                float now = Time.realtimeSinceStartup + (90 + tick) * Dt;
                TickCompositeGroups(root, now);
                yield return null;
            }

            Assert.AreEqual(
                0,
                SpawnedPartCount(composite),
                "skill " + skillId + " preshot parts must end after lifetime");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static CompositePart FindPart(CompositePart[] parts, string assetKey)
    {
        if (parts == null)
            return null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null && string.Equals(parts[i].name, assetKey, System.StringComparison.OrdinalIgnoreCase))
                return parts[i];
        }

        return null;
    }

    static int SpawnedPartCount(CompositeEffectV2 composite)
    {
        if (composite == null || SpawnedField == null)
            return 0;
        return ((IDictionary)SpawnedField.GetValue(composite))?.Count ?? 0;
    }

    static void TickCompositeGroups(GameObject root, float now)
    {
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            FieldInfo runtimeField =
                typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
            object runtime = runtimeField?.GetValue(group);
            MethodInfo tick = runtime?.GetType().GetMethod("Tick", BindingFlags.Instance | BindingFlags.Public);
            tick?.Invoke(runtime, new object[] { now });
        }
    }
}