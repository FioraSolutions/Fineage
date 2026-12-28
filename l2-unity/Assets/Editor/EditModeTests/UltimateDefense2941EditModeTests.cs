using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2941 PR B: manual UC emission duration + pawn-attached skill VFX cleanup.</summary>
public sealed class UltimateDefense2941EditModeTests
{
    const string UdCaPrefab =
        "Assets/Resources/Data/Effects/imported-missing/mo_ultimate_defence_ca/mo_ultimate_defence_ca/mo_ultimate_defence_ca.prefab";

    const string UdCaUc =
        "Assets/Resources/Data/Effects/imported-missing/mo_ultimate_defence_ca/mo_ultimate_defence_ca/mo_ultimate_defence_ca.uc";

    const string ImpactListRel =
        "Assets/Editor/EditModeTests/l2effect_uc_emission_duration_impact_2941.txt";

    [Test]
    public void Manual_rate_emitter_duration_matches_uc_for_mo_ultimate_defence_ca_def()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFile(UdCaUc, out List<UcEmitterDefinition> emitters, out string err),
            err);
        UcEmitterDefinition def = emitters.Find(e => e.EmitterName == "MeshEmitter40");
        Assert.IsNotNull(def);
        Assert.IsTrue(def.HasAutomaticInitialSpawning);
        Assert.IsFalse(def.AutomaticInitialSpawning);

        float duration = L2EffectUcEmissionDurationEditor.ComputeFromUcEmitter(def);
        Assert.AreEqual(29.373333f, duration, 0.02f,
            "MaxParticles=88 @ 3 pps manual spawn ≈ 29.33s (+ delay) per Interlude retail");
    }

    [Test]
    public void Burst_emitter_at_end_still_uses_lifetime_plus_delay_not_rate_span()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFile(UdCaUc, out List<UcEmitterDefinition> emitters, out string err),
            err);
        UcEmitterDefinition bangEnd = emitters.Find(e => e.EmitterName == "SpriteEmitter0");
        Assert.IsNotNull(bangEnd);
        Assert.GreaterOrEqual(bangEnd.InitialParticlesPerSecond, L2EffectUcEmissionDuration.BurstRateThreshold);

        float duration = L2EffectUcEmissionDurationEditor.ComputeFromUcEmitter(bangEnd);
        Assert.AreEqual(29.75f, duration, 0.01f);
    }

    [Test]
    public void Mo_ultimate_defence_ca_prefab_def_emitter_uses_manual_duration_at_runtime()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UdCaPrefab);
        Assert.IsNotNull(prefab, UdCaPrefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            ParticleGroupV2 def = FindEmitter(instance.transform, "MeshEmitter40");
            Assert.IsNotNull(def);
            Assert.Less(def.AuthoredDuration, 30.5f);
            Assert.Greater(def.AuthoredDuration, 28.5f);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Mo_ultimate_defence_ca_brighten_materials_keep_dst_blend_six()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UdCaPrefab);
        Assert.IsNotNull(prefab);
        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || renderer.sharedMaterial == null)
            {
                continue;
            }

            Material mat = renderer.sharedMaterial;
            if (!mat.HasProperty("_DstBlend"))
            {
                continue;
            }

            if (mat.GetFloat("_SrcBlend") == 1f && mat.GetFloat("_DstBlend") == 6f)
            {
                return;
            }
        }

        Assert.Fail("Expected at least one Brighten material with _DstBlend 6 on mo_ultimate_defence_ca prefab");
    }

    [Test]
    public void Impact_list_includes_ud_ca_sustained_emitters()
    {
        string impactPath = Path.Combine(Application.dataPath, "..", ImpactListRel);
        string text = File.ReadAllText(impactPath);
        StringAssert.Contains("mo_ultimate_defence_ca/mo_ultimate_defence_ca.uc\tMeshEmitter40", text);
        StringAssert.Contains("mo_ultimate_defence_ca/mo_ultimate_defence_ca.uc\tSpriteEmitter56", text);
    }

    [Test]
    public void Kill_does_not_clear_untagged_hit_vfx_on_corpse()
    {
        GameObject pawn = new GameObject("Pawn2941");
        try
        {
            Transform bone = new GameObject("Bip01 Spine").transform;
            bone.SetParent(pawn.transform, false);

            GameObject hitGo = new GameObject("hit_flash_impact");
            hitGo.transform.SetParent(bone, false);
            hitGo.AddComponent<L2Particle>();

            Entity entity = pawn.AddComponent<Entity>();
            entity.Status = new Status();
            entity.SetDead(true);
            Assert.IsNotNull(pawn.GetComponentInChildren<L2Particle>(true),
                "kill must not tear down attached hit/impact VFX on the corpse");
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void CopyToSpawned_tags_composite_skill_part_like_production_spawn()
    {
        GameObject pawn = new GameObject("Pawn2941_copy_spawn");
        try
        {
            Transform bone = new GameObject("Bip01 Spine").transform;
            bone.SetParent(pawn.transform, false);

            GameObject castVisualRoot = new GameObject("skill_cast_visual_root");
            castVisualRoot.transform.SetParent(bone, false);
            SkillCastVisualTag.StampTree(castVisualRoot, casterObjectId: 42, generation: 99);

            GameObject shotGo = new GameObject("mo_ultimate_defence_ca_shot");
            shotGo.transform.SetParent(bone, false);
            shotGo.AddComponent<L2Particle>();
            SkillCastVisualTag.CopyToSpawned(castVisualRoot.transform, shotGo);

            Assert.AreEqual(99UL, SkillCastVisualTag.GenerationOf(shotGo, 42),
                "bone-attached shot must inherit cast tag via CopyToSpawned, not test-only Stamp on the shot");

            Entity entity = pawn.AddComponent<Entity>();
            entity.Status = new Status();
            EntityPawnAttachedSkillEffectCleanup.ClearUnderPawn(pawn.transform);
            Assert.IsTrue(shotGo == null, "tagged spawned shot must be destroyed on pool reuse");
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Pool_cleanup_removes_skill_cast_vfx_but_preserves_weapon_glow_and_model_base_effect()
    {
        GameObject pawn = new GameObject("Pawn2941_pool");
        try
        {
            Transform bone = new GameObject("Bip01 Spine").transform;
            bone.SetParent(pawn.transform, false);

            GameObject weaponGlowGo = new GameObject("weapon_enchant_glow");
            weaponGlowGo.transform.SetParent(bone, false);
            weaponGlowGo.AddComponent<WeaponGlowView>();

            GameObject modelFxGo = new GameObject("builtin_model_deco_l2particle");
            modelFxGo.transform.SetParent(bone, false);
            modelFxGo.AddComponent<L2Particle>();

            GameObject skillGo = new GameObject("mo_ultimate_defence_ca_shot");
            skillGo.transform.SetParent(bone, false);
            skillGo.AddComponent<L2Particle>();
            SkillCastVisualTag.Stamp(skillGo, casterObjectId: 42, generation: 99);

            Entity entity = pawn.AddComponent<Entity>();
            entity.Status = new Status();
            EntityPawnAttachedSkillEffectCleanup.ClearUnderPawn(pawn.transform);

            Assert.IsTrue(skillGo == null, "skill-cast VFX must be destroyed on pool reuse");
            Assert.IsNotNull(pawn.GetComponentInChildren<WeaponGlowView>(true),
                "weapon glow must survive pool cleanup");
            Assert.IsNotNull(pawn.GetComponentInChildren<L2Particle>(true),
                "built-in / non–skill-cast BaseEffect must survive pool cleanup");

            EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
            Assert.IsNotNull(pawn.GetComponentInChildren<WeaponGlowView>(true));
            Assert.IsNotNull(pawn.GetComponentInChildren<L2Particle>(true));
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Pawn_attached_skill_shot_is_removed_on_pool_reset_not_on_kill()
    {
        GameObject pawn = new GameObject("Pawn2941_shot");
        try
        {
            Transform bone = new GameObject("Bip01 Spine").transform;
            bone.SetParent(pawn.transform, false);

            GameObject fxGo = new GameObject("mo_ultimate_defence_ca_shot");
            fxGo.transform.SetParent(bone, false);
            fxGo.AddComponent<L2Particle>();
            SkillCastVisualTag.Stamp(fxGo, casterObjectId: 42, generation: 99);

            Entity entity = pawn.AddComponent<Entity>();
            entity.Status = new Status();
            entity.SetDead(true);
            Assert.IsNotNull(pawn.GetComponentInChildren<L2Particle>(true),
                "sustained UD shot may outlive the killing blow on the corpse");

            EntityPawnAttachedSkillEffectCleanup.ClearUnderPawn(pawn.transform);
            Assert.IsTrue(pawn.GetComponentInChildren<L2Particle>(true) == null);
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Mesh_emitter40_playback_spawns_through_28s_with_short_particle_lifetime()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UdCaPrefab);
        Assert.IsNotNull(prefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            LogAssert.ignoreFailingMessages = true;
            ParticleGroupV2 group = FindEmitter(instance.transform, "MeshEmitter40");
            Assert.IsNotNull(group);
            L2Particle particle = instance.GetComponent<L2Particle>();
            Assert.IsNotNull(particle);
            particle.BindLifetimeToAuthoredStreams();
            ParticleEmitterV2.BindAuthoredTiming(particle);

            float playAt = Time.realtimeSinceStartup;
            particle.Play();

            float dt = 0.05f;
            float now = playAt;
            int spawnedAt5 = -1;
            int spawnedAt15 = -1;
            int spawnedAt28 = -1;
            bool reachedEnd = false;

            for (int step = 0; step < 700; step++)
            {
                now += dt;
                group.TickAt(now);
                float age = now - playAt;
                if (age >= 5f && spawnedAt5 < 0)
                {
                    spawnedAt5 = ReadSpawnedTotal(group);
                    float lifetime = ReadParticleLifetime(group);
                    Assert.IsFalse(float.IsNaN(lifetime) || float.IsInfinity(lifetime),
                        "particle lifetime must be resolved from runtime");
                    Assert.Greater(lifetime, 0f);
                    Assert.Less(lifetime, 2.5f,
                        "particle life must stay near authored ~1s, not emission-window ~29s");
                }

                if (age >= 15f && spawnedAt15 < 0)
                {
                    spawnedAt15 = ReadSpawnedTotal(group);
                }

                if (age >= 28f && spawnedAt28 < 0)
                {
                    spawnedAt28 = ReadSpawnedTotal(group);
                }

                if (age >= 31.5f)
                {
                    Assert.AreEqual(0, group.ActiveParticleCount,
                        "after ~31s sustained UD emission should have drained");
                    reachedEnd = true;
                    break;
                }
            }

            Assert.IsTrue(reachedEnd, "playback loop must reach t=31.5s");
            Assert.Greater(spawnedAt5, 8, "expected continued spawning by t=5s");
            Assert.Greater(spawnedAt15, spawnedAt5, "expected more spawns by t=15s");
            Assert.Greater(spawnedAt28, spawnedAt15, "expected more spawns by t=28s");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            Object.DestroyImmediate(instance);
        }
    }

    const string UdACaPrefab =
        "Assets/Resources/Data/Effects/imported-missing/mo_ultimate_defence_a_ca/mo_ultimate_defence_a_ca/mo_ultimate_defence_a_ca.prefab";

    const string Defense2MeshPath =
        "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/defense2.asset";

    [TestCase(UdCaPrefab)]
    [TestCase(UdACaPrefab)]
    public void Mesh_emitter40_particle_slots_use_interlude_defense2_mesh(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        Mesh defense2 = AssetDatabase.LoadAssetAtPath<Mesh>(Defense2MeshPath);
        Assert.IsNotNull(defense2, "defense2.asset must be baked from Interlude LineageEffectsStaticmeshes.Etc.defense2");

        ParticleGroupV2 group = FindEmitter(prefab.transform, "MeshEmitter40");
        Assert.IsNotNull(group, "MeshEmitter40 missing in " + prefabPath);
        MeshFilter[] filters = group.GetComponentsInChildren<MeshFilter>(true);
        Assert.Greater(filters.Length, 0, "MeshEmitter40 has no particle MeshFilter slots");

        foreach (MeshFilter filter in filters)
        {
            Mesh mesh = filter.sharedMesh;
            Assert.IsNotNull(mesh, "MeshEmitter40 slot " + filter.name + " has no mesh");
            Assert.AreNotEqual("Quad", mesh.name, "MeshEmitter40 slot " + filter.name + " still uses builtin Quad");
            Assert.AreSame(defense2, mesh, "MeshEmitter40 slot " + filter.name + " must use defense2");
            Assert.Greater(mesh.vertexCount, 4, "defense2 must be a real shield mesh");
            int indices = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                indices += (int)mesh.GetIndexCount(sub);
            }

            Assert.Greater(indices / 3, 4, "defense2 must have more than a quad's triangles");
        }
    }

    [Test]
    public void Ud_sprite_emitter56_authors_manual_rate_emission_window()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UdCaPrefab);
        ParticleGroupV2 group = FindEmitter(prefab.transform, "SpriteEmitter56");
        Assert.IsNotNull(group);
        ParticleGroupAuthoring authoring = group.CaptureAuthoring();
        Assert.IsTrue(authoring.usesManualRateEmissionWindow);
        Assert.AreEqual(116, authoring.maxCount);
    }

    [UnityTest]
    public IEnumerator Manual_rate_particle_group_clones_past_sixty_four_up_to_max_count()
    {
        yield return new EnterPlayMode();

        ParticleGroupV2 group = null;
        try
        {
            group = BuildParticleGroupCloneHarness(
                automaticInitialSpawning: false,
                maxCount: 116,
                countPerSecond: 4,
                respawnDeadParticles: false);
            Assert.IsTrue(group.CaptureAuthoring().usesManualRateEmissionWindow);
            group.PlayPart();
            Assert.AreEqual(116, ReadParticleGroupSlotCount(group));
        }
        finally
        {
            if (group != null)
            {
                Object.Destroy(group.gameObject);
            }
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Automatic_particle_group_respects_sixty_four_clone_limit()
    {
        yield return new EnterPlayMode();

        ParticleGroupV2 group = null;
        try
        {
            group = BuildParticleGroupCloneHarness(
                automaticInitialSpawning: true,
                maxCount: 1200,
                countPerSecond: 200,
                respawnDeadParticles: true);
            Assert.IsFalse(group.CaptureAuthoring().usesManualRateEmissionWindow);
            group.PlayPart();
            Assert.AreEqual(64, ReadParticleGroupSlotCount(group));
        }
        finally
        {
            if (group != null)
            {
                Object.Destroy(group.gameObject);
            }
        }

        yield return new ExitPlayMode();
    }

    static ParticleGroupV2 FindEmitter(Transform root, string emitterName)
    {
        ParticleGroupV2[] groups = root.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null && groups[i].name == emitterName)
            {
                return groups[i];
            }
        }

        return null;
    }

    static object Runtime(ParticleGroupV2 group)
    {
        FieldInfo field = typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(group);
    }

    static int ReadSpawnedTotal(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        if (runtime == null)
        {
            return 0;
        }

        PropertyInfo prop = runtime.GetType().GetProperty("SpawnedTotal");
        return prop != null ? (int)prop.GetValue(runtime) : 0;
    }

    static float ReadParticleLifetime(ParticleGroupV2 group)
    {
        object runtime = Runtime(group);
        if (runtime == null)
        {
            return float.NaN;
        }

        FieldInfo field = runtime.GetType().GetField("_particleLifetime", BindingFlags.Instance | BindingFlags.NonPublic);
        return field != null ? (float)field.GetValue(runtime) : float.NaN;
    }

    static ParticleGroupV2 BuildParticleGroupCloneHarness(
        bool automaticInitialSpawning,
        int maxCount,
        int countPerSecond,
        bool respawnDeadParticles)
    {
        GameObject hostGo = new GameObject("pgv2_clone_harness");
        GameObject slotGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        slotGo.transform.SetParent(hostGo.transform, false);
        Renderer renderer = slotGo.GetComponent<Renderer>();
        ParticleGroupV2 group = hostGo.AddComponent<ParticleGroupV2>();
        SerializedObject serialized = new SerializedObject(group);
        serialized.FindProperty("_particles").arraySize = 1;
        serialized.FindProperty("_particles").GetArrayElementAtIndex(0).objectReferenceValue = renderer;
        serialized.FindProperty("_maxCount").intValue = maxCount;
        serialized.FindProperty("_countPerSecond").floatValue = countPerSecond;
        serialized.FindProperty("_automaticInitialSpawning").boolValue = automaticInitialSpawning;
        serialized.FindProperty("_respawnDeadParticles").boolValue = respawnDeadParticles;
        serialized.FindProperty("_cloneParticlesToMaxCount").boolValue = true;
        serialized.FindProperty("_cloneParticleLimit").intValue = 64;
        serialized.FindProperty("_duration").floatValue = 2f;
        serialized.FindProperty("_hasFixedDuration").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return group;
    }

    static int ReadParticleGroupSlotCount(ParticleGroupV2 group)
    {
        FieldInfo field = typeof(ParticleGroupV2).GetField(
            "_runtime",
            BindingFlags.Instance | BindingFlags.NonPublic);
        object runtime = field?.GetValue(group);
        if (runtime == null)
        {
            return 0;
        }

        PropertyInfo slotCount = runtime.GetType().GetProperty("SlotCount");
        return slotCount != null ? (int)slotCount.GetValue(runtime) : 0;
    }
}