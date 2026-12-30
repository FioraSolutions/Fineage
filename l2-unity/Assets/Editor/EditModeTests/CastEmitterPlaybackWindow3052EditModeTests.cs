using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3052: cast-bound emitter playback window and skill cast visual lifecycle.</summary>
public sealed class CastEmitterPlaybackWindow3052EditModeTests
{
    const string AuraBurnCaPrefab =
        "Assets/Resources/Data/Effects/el_aura_burn_v1231/el_aura_burn_ca/el_aura_burn_ca.prefab";

    const float Dt = 1f / 60f;

    [Test]
    public void Four_hundred_ms_server_hit_unchanged_from_server_hit()
    {
        var timing = DelayedManualTiming(0.2f, 6);
        float window = CastEmitterPlaybackWindow.ResolveEmitterPlaybackWindowSeconds(0.4f, in timing);
        Assert.AreEqual(0.4f, window, 1e-4f);
    }

    [Test]
    public void Short_server_hit_extends_to_delay_plus_first_particle()
    {
        var timing200 = DelayedManualTiming(0.2f, 6);
        float meshWindow = CastEmitterPlaybackWindow.ResolveEmitterPlaybackWindowSeconds(0.08f, in timing200);
        Assert.AreEqual(0.2f + 1f / 6f, meshWindow, 1e-4f);

        var timing300 = DelayedManualTiming(0.3f, 8);
        float spriteWindow = CastEmitterPlaybackWindow.ResolveEmitterPlaybackWindowSeconds(0.08f, in timing300);
        Assert.AreEqual(0.3f + 1f / 8f, spriteWindow, 1e-4f);
    }

    [UnityTest]
    public IEnumerator Delayed_emitters_each_spawn_particles_after_extended_window()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        Assert.IsNotNull(prefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            float serverHit = 0.08f;
            ParticleGroupV2 mesh = FindGroupByStartDelay(instance, 0.2f);
            ParticleGroupV2 sprite = FindGroupByStartDelay(instance, 0.3f);
            Assert.IsNotNull(mesh, "MeshEmitter with 0.2s delay");
            Assert.IsNotNull(sprite, "SpriteEmitter with 0.3s delay");

            mesh.SetEmissionWindow(mesh.ComputeCastBoundPlaybackWindowSeconds(serverHit), EmitterStopMode.Drain);
            sprite.SetEmissionWindow(sprite.ComputeCastBoundPlaybackWindowSeconds(serverHit), EmitterStopMode.Drain);

            float meshLife = 0.5f;
            float spriteLife = 0.4f;
            PlayGroup(mesh, meshLife, serverHit);
            PlayGroup(sprite, spriteLife, serverHit);

            int meshSpawned = 0;
            int spriteSpawned = 0;
            for (int tick = 0; tick < 90; tick++)
            {
                float now = tick * Dt;
                TickGroup(mesh, now);
                TickGroup(sprite, now);
                meshSpawned = Mathf.Max(meshSpawned, ReadSpawnedTotal(mesh));
                spriteSpawned = Mathf.Max(spriteSpawned, ReadSpawnedTotal(sprite));
            }

            Assert.Greater(meshSpawned, 0, "0.2s delayed MeshEmitter must emit at least one particle");
            Assert.Greater(spriteSpawned, 0, "0.3s delayed SpriteEmitter must emit at least one particle");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }

        yield return null;
    }

    [UnityTest]
    public IEnumerator Cancel_after_50ms_prevents_delayed_spawn()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            ParticleGroupV2 mesh = FindGroupByStartDelay(instance, 0.2f);
            mesh.SetEmissionWindow(0.5f, EmitterStopMode.Drain);
            PlayGroup(mesh, 0.5f, 0.08f);
            TickGroup(mesh, 0.05f);
            mesh.StopPart();
            for (int tick = 0; tick < 60; tick++)
            {
                TickGroup(mesh, 0.05f + tick * Dt);
            }

            Assert.AreEqual(0, ReadSpawnedTotal(mesh), "cancel before delay must emit nothing");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }

        yield return null;
    }

    [Test]
    public void Skill_visual_lifetime_at_400ms_extends_to_uc_minimum_for_aura_flare_row()
    {
        SkillVisualResolution resolution = ResolveAuraFlareRow();
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(0.4f, resolution);
        // UC manual sprite emitter: InitialDelay=0.3, IPS=8 → min window 0.3 + 1/8 = 0.425s
        Assert.AreEqual(0.3f + 1f / 8f, life, 1e-3f);
    }

    [Test]
    public void Skill_visual_lifetime_at_500ms_matches_server_hit_for_aura_flare_row()
    {
        SkillVisualResolution resolution = ResolveAuraFlareRow();
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(0.5f, resolution);
        Assert.AreEqual(0.5f, life, 1e-3f);
    }

    static SkillVisualResolution ResolveAuraFlareRow()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        return catalog.Resolve(1231, 1, HasPrefab);
    }

    [Test]
    public void Skill_visual_lifetime_extends_short_hit_for_aura_flare_row()
    {
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution resolution = catalog.Resolve(1231, 1, HasPrefab);
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(0.08f, resolution);
        Assert.Greater(life, 0.4f, "short hit must extend through slower cast emitters");
        Assert.LessOrEqual(life, 0.43f);
    }

    [Test]
    public void Cast_delay_audit_lists_casting_effects_with_delay_above_short_cast()
    {
        const float hypotheticalFastHit = 0.1f;
        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        var affected = new List<string>();
        foreach (int skillId in SampleCastingSkillIds())
        {
            SkillVisualResolution resolution = catalog.Resolve(skillId, 1, HasPrefab);
            float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(hypotheticalFastHit, resolution);
            if (life > hypotheticalFastHit + 1e-3f)
            {
                affected.Add(skillId + " presentation=" + life.ToString("F3") + "s");
            }
        }

        StringAssert.Contains("1231", string.Join(",", affected));
        Assert.GreaterOrEqual(affected.Count, 3, "audit must list multiple delayed cast effects");
        Debug.Log("[#3052] Cast effects extending past hypothetical 100ms hit:\n" + string.Join("\n", affected));
    }

    static IEnumerable<int> SampleCastingSkillIds()
    {
        yield return 1231;
        yield return 1237;
        yield return 1172;
        yield return 1264;
        yield return 1288;
    }

    static bool HasPrefab(string assetKey)
    {
        BaseEffect effect;
        string path;
        return SkillVisualRuntime.TryLoadPrefab(assetKey, out effect, out path);
    }

    static L2EffectUcEmissionDuration.EmitterTiming DelayedManualTiming(float delay, int ips)
    {
        return new L2EffectUcEmissionDuration.EmitterTiming
        {
            InitialDelaySeconds = delay,
            InitialParticlesPerSecond = ips,
            HasInitialParticlesPerSecond = true,
            MaxParticles = 18,
            AutomaticInitialSpawning = false,
            RespawnDeadParticles = false,
            LifetimeSeconds = 0.5f,
        };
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

    static void PlayGroup(ParticleGroupV2 group, float particleLife, float serverHit)
    {
        var settings = ScriptableObject.CreateInstance<EffectParticle>();
        settings.defaultLifeTime = serverHit;
        var cast = new MagicCastData();
        cast.HitTime = serverHit;
        group.Setup(settings, cast);
        group.PlayPart();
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