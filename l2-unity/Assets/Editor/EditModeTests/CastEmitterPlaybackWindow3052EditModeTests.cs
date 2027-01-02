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
            float playOrigin = Time.realtimeSinceStartup;
            PlayGroup(mesh, meshLife, serverHit);
            PlayGroup(sprite, spriteLife, serverHit);
            int meshSpawned = 0;
            int spriteSpawned = 0;
            for (int tick = 0; tick < 90; tick++)
            {
                float now = playOrigin + tick * Dt;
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
    public void Skill_visual_lifetime_at_400ms_extends_to_uc_minimum_plus_particle_drain()
    {
        SkillVisualResolution resolution = ResolveAuraFlareRow();
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(0.4f, resolution);
        float emissionStop = 0.3f + 1f / 8f;
        Assert.Greater(life, emissionStop + 0.01f, "presentation includes particle lifetime after emission stop");
        Assert.LessOrEqual(life, emissionStop + 0.55f);
    }

    [Test]
    public void Skill_visual_lifetime_at_500ms_includes_particle_drain_after_emit_stops()
    {
        SkillVisualResolution resolution = ResolveAuraFlareRow();
        float life = SkillVisualPlayback.ResolveCastPresentationLifeSeconds(0.5f, resolution);
        Assert.Greater(life, 0.5f + 0.01f, "retail Aura Flare at 500ms server hit must outlive hit for particle drain");
        Assert.LessOrEqual(life, 1.05f);
    }

    [Test]
    public void Presentation_seconds_add_authored_particle_life_to_emission_stop()
    {
        var timing = DelayedManualTiming(0.2f, 6);
        float presentation = CastEmitterPlaybackWindow.ResolveEmitterPresentationSeconds(0.5f, in timing, 0.5f);
        Assert.AreEqual(0.5f + 0.5f, presentation, 1e-4f);
    }

    [Test]
    public void Hit_time_zero_uses_legacy_emitter_window_on_stationary_part()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        Assert.IsNotNull(prefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            var part = new StationaryPart();
            var settings = ScriptableObject.CreateInstance<EffectParticle>();
            settings.defaultLifeTime = 2f;
            var cast = new MagicCastData { HitTime = 0f };
            part.ConfigurePlayback(instance.GetComponent<BaseEffect>(), settings, cast, default);
            ParticleGroupV2 mesh = FindGroupByStartDelay(instance, 0.2f);
            FieldInfo windowField = typeof(ParticleGroupV2).GetField(
                "_emissionWindow",
                BindingFlags.Instance | BindingFlags.NonPublic);
            float window = (float)windowField.GetValue(mesh);
            Assert.AreEqual(2f, window, 1e-3f, "HitTime=0 must use EffectCastDurationResolver / settings lifetime");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Max_cast_presentation_includes_fixed_duration_emitter_authored_timeline()
    {
        const string SongEarthPrefab =
            "Assets/Resources/Data/Effects/viz_264/ph_song_of_earth_ta/ph_song_of_earth_ta.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SongEarthPrefab);
        Assert.IsNotNull(prefab);
        float serverHit = 2.5f;
        float presentation = CastEmitterPlaybackWindow.MaxCastPresentationSeconds(serverHit, prefab.transform);
        Assert.Greater(presentation, serverHit + 1f,
            "Song cast VFX must outlive short server hit through fixed-duration sword/ring emitters");
        Assert.GreaterOrEqual(presentation, 11f);
    }

    [Test]
    public void Fixed_duration_emitter_skips_cast_bound_window_on_stationary_part()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraBurnCaPrefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            ParticleGroupV2[] groups = instance.GetComponentsInChildren<ParticleGroupV2>(true);
            ParticleGroupV2 target = groups[0];
            FieldInfo fixedField = typeof(ParticleGroupV2).GetField(
                "_hasFixedDuration",
                BindingFlags.Instance | BindingFlags.NonPublic);
            fixedField.SetValue(target, true);
            var part = new StationaryPart();
            var cast = new MagicCastData { HitTime = 0.25f };
            part.ConfigurePlayback(instance.GetComponent<BaseEffect>(), null, cast, default);
            FieldInfo external = typeof(ParticleGroupV2).GetField(
                "_hasExternalEmissionWindow",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsFalse((bool)external.GetValue(target));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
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
        Assert.Greater(life, 0.85f, "short hit must extend through cast emitters and particle drain");
        Assert.LessOrEqual(life, 0.95f);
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