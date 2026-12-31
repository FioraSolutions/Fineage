using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>Refs #3052: detached cast outlive cleanup on death, despawn, and pool return.</summary>
public sealed class SkillCastOutliveCleanup3052EditModeTests
{
    const string AuraBurnCaPrefab =
        "Assets/Resources/Data/Effects/el_aura_burn_v1231/el_aura_burn_ca/el_aura_burn_ca.prefab";

    const float Dt = 1f / 60f;

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    [Test]
    public void Caster_died_after_outlive_handoff_clears_detached_visual()
    {
        GameObject root = HandoverOutliveToDetachedCast(new SkillCastId(7031, 8UL), SkillCastEndReason.Superseded);
        try
        {
            var director = new SkillCastProductionVisualDirector(BuildMagic(1231), null, null);
            director.EndCast(new SkillCastId(7031, 8UL), SkillCastEndReason.CasterDied);
            Assert.IsTrue(root == null, "death must clear outlive even when LiveByCastId has no handle");
        }
        finally
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            ClearLiveHandles();
            SkillCastEndLedger.ClearAll();
        }
    }

    [Test]
    public void Despawn_while_outlive_effect_finishes_clears_detached_visual()
    {
        GameObject root = HandoverOutliveToDetachedCast(new SkillCastId(7032, 9UL), SkillCastEndReason.Completed);
        try
        {
            var director = new SkillCastProductionVisualDirector(BuildMagic(1231), null, null);
            director.EndCast(new SkillCastId(7032, 9UL), SkillCastEndReason.Despawned);
            Assert.IsTrue(root == null, "despawn must clear detached outlive without a live director handle");
        }
        finally
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            ClearLiveHandles();
            SkillCastEndLedger.ClearAll();
        }
    }

    [Test]
    public void Pool_reuse_while_outlive_effect_finishes_clears_detached_visual()
    {
        const int CasterId = 7033;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        SkillCastVisualTag.StampTree(root, CasterId, 10UL);
        try
        {
            SkillCastVisualOutlive.AttachIfNeeded(root, 2f, CasterId);
            Assert.IsNotNull(root.GetComponent<SkillCastVisualOutlive>());

            var entityGo = new GameObject("pool-pawn");
            MonsterEntity entity = entityGo.AddComponent<MonsterEntity>();
            entity.Identity = new EntityIdentity { Id = CasterId };

            EntityPawnAttachedSkillEffectCleanup.ClearForPawn(entity);
            Assert.IsTrue(root == null);

            Object.DestroyImmediate(entityGo);
        }
        finally
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }
    }

    [Test]
    public void Cancelled_before_hit_destroys_visual_immediately()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            RegisterHandle(live, new SkillCastId(7034, 11UL), root, 0.5f, 1.0f, hasReleased: false);
            director.EndCast(new SkillCastId(7034, 11UL), SkillCastEndReason.Cancelled);
            Assert.IsTrue(root == null, "pre-hit cancel must tear down the live cast root immediately");
            Assert.IsNull(root.GetComponent<SkillCastVisualOutlive>());
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
        }
    }

    [UnityTest]
    public IEnumerator Interrupted_after_hit_emitting_particles_after_outlive_handoff()
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        float serverHit = 0.5f;
        try
        {
            ConfigureAuraCastEmitters(root, serverHit);
            RegisterHandle(live, new SkillCastId(7035, 12UL), root, serverHit, 1.0f, hasReleased: true);
            director.EndCast(new SkillCastId(7035, 12UL), SkillCastEndReason.Interrupted);
            Assert.IsNotNull(root);
            Assert.IsNotNull(root.GetComponent<SkillCastVisualOutlive>());

            ParticleGroupV2 mesh = FindGroupByStartDelay(root, 0.2f);
            Assert.IsNotNull(mesh);
            float playOrigin = Time.realtimeSinceStartup;
            int spawned = 0;
            for (int tick = 0; tick < 90; tick++)
            {
                float now = playOrigin + tick * Dt;
                TickGroup(mesh, now);
                spawned = Mathf.Max(spawned, ReadSpawnedTotal(mesh));
            }

            Assert.Greater(spawned, 0, "post-hit interrupt must keep emitters draining, not only attach outlive");
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            live.Clear();
            SkillCastEndLedger.ClearAll();
        }

        yield return null;
    }

    static GameObject HandoverOutliveToDetachedCast(SkillCastId castId, SkillCastEndReason endReason)
    {
        MagicSkillUseDto magic = BuildMagic(1231);
        var director = new SkillCastProductionVisualDirector(magic, null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live.Clear();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject root = UnityEngine.Object.Instantiate(prefab);
        RegisterHandle(live, castId, root, 0.5f, 1.0f, hasReleased: true);
        director.EndCast(castId, endReason);
        Assert.IsNotNull(root.GetComponent<SkillCastVisualOutlive>());
        Assert.AreEqual(0, live.Count);
        return root;
    }

    static void ConfigureAuraCastEmitters(GameObject root, float serverHit)
    {
        var part = new StationaryPart();
        var settings = ScriptableObject.CreateInstance<EffectParticle>();
        settings.defaultLifeTime = 2f;
        var cast = new MagicCastData { HitTime = serverHit };
        part.ConfigurePlayback(root.GetComponent<BaseEffect>(), settings, cast, default);
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            groups[i]?.PlayPart();
        }
    }

    static void RegisterHandle(
        IDictionary live,
        SkillCastId castId,
        GameObject root,
        float serverHit,
        float presentationLife,
        bool hasReleased)
    {
        Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle",
            BindingFlags.NonPublic);
        object handle = Activator.CreateInstance(handleType, castId);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        handleType.GetField("ServerHitSeconds").SetValue(handle, serverHit);
        handleType.GetField("PresentationLifeSeconds").SetValue(handle, presentationLife);
        live[castId] = handle;
        SkillCastEndLedger.BindPipelineCast(castId.CasterObjectId, castId.Generation, 1231);
        if (hasReleased)
        {
            SkillCastEndLedger.MarkReleased(castId.CasterObjectId);
        }
    }

    static void ClearLiveHandles()
    {
        if (LiveByCastIdField?.GetValue(null) is IDictionary dict)
        {
            dict.Clear();
        }
    }

    static MagicSkillUseDto BuildMagic(int skillId)
    {
        MagicSkillUseDto dto = new MagicSkillUseDto();
        dto.InitFromNet(7001, 0, skillId, 1, 80, 80, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    static ParticleGroupV2 FindGroupByStartDelay(GameObject root, float delay)
    {
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            FieldInfo field = typeof(ParticleGroupV2).GetField("_startDelay", BindingFlags.Instance | BindingFlags.NonPublic);
            float value = (float)field.GetValue(group);
            if (Mathf.Abs(value - delay) < 1e-3f)
            {
                return group;
            }
        }

        return null;
    }

    static void TickGroup(ParticleGroupV2 group, float now)
    {
        FieldInfo runtimeField = typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
        object runtime = runtimeField.GetValue(group);
        MethodInfo tick = runtime.GetType().GetMethod("Tick", BindingFlags.Instance | BindingFlags.Public);
        tick.Invoke(runtime, new object[] { now });
    }

    static int ReadSpawnedTotal(ParticleGroupV2 group)
    {
        FieldInfo runtimeField = typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
        if (runtimeField == null)
        {
            return 0;
        }

        object runtime = runtimeField.GetValue(group);
        if (runtime == null)
        {
            return 0;
        }

        PropertyInfo prop = runtime.GetType().GetProperty("SpawnedTotal");
        return prop != null ? (int)prop.GetValue(runtime) : 0;
    }
}