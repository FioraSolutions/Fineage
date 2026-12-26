using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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
    public void Pawn_attached_skill_effect_is_removed_on_death_pool_reset_and_despawn_disable()
    {
        GameObject pawn = new GameObject("Pawn2941");
        Transform bone = new GameObject("Bip01 Spine").transform;
        bone.SetParent(pawn.transform, false);

        GameObject fxGo = new GameObject("mo_ultimate_defence_ca_shot");
        fxGo.transform.SetParent(bone, false);
        L2Particle fx = fxGo.AddComponent<L2Particle>();
        SkillCastVisualTag.Stamp(fxGo, casterObjectId: 42, generation: 99);

        Assert.IsNotNull(pawn.GetComponentInChildren<L2Particle>(true));
        EntityPawnAttachedSkillEffectCleanup.ClearUnderPawn(pawn.transform);
        Assert.IsNull(pawn.GetComponentInChildren<L2Particle>(true),
            "outliving shot VFX must not remain on the pooled pawn skeleton");

        Object.DestroyImmediate(pawn);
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
}