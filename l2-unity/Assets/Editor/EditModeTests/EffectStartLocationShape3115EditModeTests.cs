using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #3115 / #3056: UC start-location shape → committed material fields.</summary>
public sealed class EffectStartLocationShape3115EditModeTests
{
    const string BodyToMindTaUc =
        "Assets/Resources/Data/Effects/bl_body_to_mind_v1157/bl_body_to_mind_ta.uc";
    const string BodyToMindTaSpriteMat =
        "Assets/Resources/Data/Effects/bl_body_to_mind_v1157/bl_body_to_mind_ta/SpriteEmitter1.mat";
    const string BodyToMindTaBeamMat =
        "Assets/Resources/Data/Effects/bl_body_to_mind_v1157/bl_body_to_mind_ta/BeamEmitter1.mat";
    const string IceDaggerBubbleMat =
        "Assets/Resources/Data/Effects/el_ice_dagger_v1237/el_ice_dagger_ca/SpriteEmitter2.mat";
    const string WarCrySpriteMat =
        "Assets/Resources/Data/Effects/mo_war_cry_v78/mo_war_cry_ca/SpriteEmitter24.mat";
    const string WarCryUc =
        "Assets/Resources/Data/Effects/mo_war_cry_v78/mo_war_cry_ca.uc";

    const string UltimateDefenseCsUc =
        "Assets/Resources/Data/Effects/s_u612_ca_a_v110/mo_ultimate_defence_cs.uc";
    const string UltimateDefenseCsSprite5Mat =
        "Assets/Resources/Data/Effects/s_u612_ca_a_v110/mo_ultimate_defence_cs/SpriteEmitter5.mat";
    const string UltimateDefenseCsMesh2Mat =
        "Assets/Resources/Data/Effects/s_u612_ca_a_v110/mo_ultimate_defence_cs/MeshEmitter2.mat";

    [TestCase("0", 0, 0f)]
    [TestCase("1", 1, 0f)]
    [TestCase("2", 2, 1f)]
    [TestCase("3", 3, 1f)]
    [TestCase("PTLS_Polar", 2, 1f)]
    [TestCase("PTLS_All", 3, 1f)]
    [TestCase("", 0, 0f)]
    public void Legacy_polar_tls_flag_matches_all_four_uc_shapes(
        string rawShape,
        int expectedHe,
        float expectedLegacyPolar)
    {
        Assert.IsTrue(
            L2EffectStartLocationShapeUtil.TryResolveHeLocationShapeOrdinal(
                new UcEmitterDefinition { StartLocationShape = rawShape },
                out int ordinal,
                out string norm),
            "shape " + rawShape);
        Assert.AreEqual(expectedHe, ordinal);
        Assert.AreEqual(
            expectedLegacyPolar,
            L2EffectStartLocationShapeUtil.LegacyPolarTlsFlag(ordinal),
            1e-4f);
    }

    [Test]
    public void Configurator_maps_all_four_shapes_on_sprite_beam_and_mesh()
    {
        foreach (string className in new[] { "SpriteEmitter", "BeamEmitter", "MeshEmitter" })
        {
            for (int shape = 0; shape <= 3; shape++)
            {
                Material mat = BakeShapeOnly(className, shape.ToString());
                try
                {
                    Assert.AreEqual((float)shape, mat.GetFloat("_HeLocationShape"), 1e-4f, className + " shape " + shape);
                    float legacy = shape == 2 || shape == 3 ? 1f : 0f;
                    if (mat.HasProperty("_FullTlsShape"))
                    {
                        Assert.AreEqual(legacy, mat.GetFloat("_FullTlsShape"), 1e-4f);
                    }

                    if (className == "BeamEmitter" && mat.HasProperty("_UsePolar"))
                    {
                        Assert.AreEqual(legacy, mat.GetFloat("_UsePolar"), 1e-4f);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(mat);
                }
            }
        }
    }

    [Test]
    public void Body_to_mind_ta_emitters_are_polar_per_uc()
    {
        Assert.IsTrue(L2EffectUcEmitterParser.TryParseFileInfo(BodyToMindTaUc, out UcFileInfo info, out _), BodyToMindTaUc);
        UcEmitterDefinition sprite = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter1");
        UcEmitterDefinition beam = info.Emitters.Find(e => e.EmitterName == "BeamEmitter1");
        Assert.IsNotNull(sprite);
        Assert.IsNotNull(beam);
        Assert.IsTrue(sprite.IsPolarShape);
        Assert.IsTrue(beam.IsPolarShape);
        Assert.AreEqual(17f, sprite.StartLocationPolarRange.Z.Min, 1e-3f);
        Assert.AreEqual(13f, beam.StartLocationPolarRange.Z.Min, 1e-3f);
    }

    [Test]
    public void Body_to_mind_configurator_sets_polar_shape_fields()
    {
        Assert.IsTrue(L2EffectUcEmitterParser.TryParseFileInfo(BodyToMindTaUc, out UcFileInfo info, out _), BodyToMindTaUc);
        UcEmitterDefinition sprite = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter1");
        Material mat = BakeFullConfigure("SpriteEmitter", sprite, info.ClassName);
        try
        {
            Assert.AreEqual(2f, mat.GetFloat("_HeLocationShape"), 1e-4f);
            Assert.AreEqual(1f, mat.GetFloat("_FullTlsShape"), 1e-4f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Body_to_mind_polar_spawn_ring_has_nonzero_horizontal_spread()
    {
        Assert.IsTrue(L2EffectUcEmitterParser.TryParseFileInfo(BodyToMindTaUc, out UcFileInfo info, out _), BodyToMindTaUc);
        UcEmitterDefinition sprite = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter1");
        Material mat = BakeFullConfigure("SpriteEmitter", sprite, info.ClassName);
        try
        {
            float width = SampleHorizontalSpreadUU(mat, 512);
            Assert.Greater(width, 8f, "polar ring must spread around body, not a center line");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Ice_dagger_bubble_committed_mat_matches_configurator_shape_fields()
    {
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                IceDaggerBubbleMat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            IceDaggerBubbleMat);
        Material expected = BakeFullConfigure(emitter.ClassName, emitter, info.ClassName);
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(IceDaggerBubbleMat);
        Assert.IsNotNull(committed);
        try
        {
            Assert.AreEqual(
                expected.GetFloat("_HeLocationShape"),
                committed.GetFloat("_HeLocationShape"),
                1e-3f);
            Assert.AreEqual(
                expected.GetFloat("_FullTlsShape"),
                committed.GetFloat("_FullTlsShape"),
                1e-3f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(expected);
        }
    }

    [Test]
    public void War_cry_sphere_shape_sets_he_location_shape_one()
    {
        Assert.IsTrue(L2EffectUcEmitterParser.TryParseFileInfo(WarCryUc, out UcFileInfo info, out _), WarCryUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter24");
        Assert.IsNotNull(em);
        Assert.IsTrue(em.IsSphereShape);
        Material configured = BakeFullConfigure(em.ClassName, em, info.ClassName);
        try
        {
            Assert.AreEqual(1f, configured.GetFloat("_HeLocationShape"), 1e-4f);
            Assert.AreEqual(0f, configured.GetFloat("_FullTlsShape"), 1e-4f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(configured);
        }
    }

    [Test]
    public void Shape_only_apply_leaves_non_shape_fields_unchanged()
    {
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(BodyToMindTaSpriteMat);
        Assert.IsNotNull(committed);
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                BodyToMindTaSpriteMat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            BodyToMindTaSpriteMat);

        Material clone = new Material(committed);
        float opacityBefore = clone.GetFloat("_Opacity");
        Vector4 colorBefore = clone.GetVector("_ColorMulMin");
        bool first = L2EffectMaterialShapeRebake.ApplyShapeFieldsOnly(clone, emitter, info.ClassName);
        bool second = L2EffectMaterialShapeRebake.ApplyShapeFieldsOnly(clone, emitter, info.ClassName);
        Assert.IsFalse(first, "committed mat shape fields should match UC after PR2 rebake");
        Assert.IsFalse(second, "second apply must be idempotent");
        Assert.AreEqual(opacityBefore, clone.GetFloat("_Opacity"), 1e-6f);
        Assert.AreEqual(colorBefore, clone.GetVector("_ColorMulMin"));
        Assert.AreEqual(2f, clone.GetFloat("_HeLocationShape"), 1e-4f);
        Assert.AreEqual(1f, clone.GetFloat("_FullTlsShape"), 1e-4f);
        UnityEngine.Object.DestroyImmediate(clone);
    }

    [Test]
    public void Configurator_uses_single_apply_start_location_shape_helper()
    {
        string text = File.ReadAllText(Path.Combine(
            Application.dataPath,
            "..",
            "Assets/Editor/L2EffectGenerator/Materials/L2EffectGeneratorMaterialConfigurator.cs"));
        StringAssert.Contains("ApplyStartLocationShapeToMaterial", text);
        StringAssert.Contains("L2EffectStartLocationShapeUtil.LegacyPolarTlsFlag", text);
        Assert.IsFalse(
            Regex.IsMatch(text, @"_FullTlsShape""\s*,\s*emitter\.IsPolarShape\s*\?\s*1"),
            "duplicate per-emitter _FullTlsShape writes should be removed");
    }

    [Test]
    public void Body_to_mind_committed_mats_match_uc_after_shape_rebake()
    {
        Material sprite = AssetDatabase.LoadAssetAtPath<Material>(BodyToMindTaSpriteMat);
        Material beam = AssetDatabase.LoadAssetAtPath<Material>(BodyToMindTaBeamMat);
        Assert.AreEqual(2f, sprite.GetFloat("_HeLocationShape"), 1e-4f);
        Assert.AreEqual(1f, sprite.GetFloat("_FullTlsShape"), 1e-4f);
        Assert.AreEqual(1f, beam.GetFloat("_UsePolar"), 1e-4f);
    }

    [Test]
    public void Mo_ultimate_defence_cs_sprite_emitter5_is_polar_per_uc()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(UltimateDefenseCsUc, out UcFileInfo info, out _),
            UltimateDefenseCsUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter5");
        Assert.IsNotNull(em);
        Assert.IsTrue(em.IsPolarShape);
        Assert.AreEqual(60f, em.StartLocationPolarRange.Z.Min, 1e-3f);
    }

    [Test]
    public void Mo_ultimate_defence_cs_sprite_emitter5_committed_mat_matches_uc_polar()
    {
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                UltimateDefenseCsSprite5Mat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            UltimateDefenseCsSprite5Mat);
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(UltimateDefenseCsSprite5Mat);
        Material expected = BakeFullConfigure(emitter.ClassName, emitter, info.ClassName);
        Assert.IsNotNull(committed);
        try
        {
            Assert.AreEqual(2f, committed.GetFloat("_HeLocationShape"), 1e-4f);
            Assert.AreEqual(1f, committed.GetFloat("_FullTlsShape"), 1e-4f);
            Assert.AreEqual(
                expected.GetFloat("_HeLocationShape"),
                committed.GetFloat("_HeLocationShape"),
                1e-3f);
            Assert.AreEqual(
                expected.GetFloat("_FullTlsShape"),
                committed.GetFloat("_FullTlsShape"),
                1e-3f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(expected);
        }
    }

    [Test]
    public void Mo_ultimate_defence_cs_mesh_emitter2_committed_mat_stays_box_shape()
    {
        Assert.IsTrue(
            L2EffectMaterialShapeRebake.TryResolveEmitterForMat(
                UltimateDefenseCsMesh2Mat,
                out UcFileInfo info,
                out UcEmitterDefinition emitter,
                out _),
            UltimateDefenseCsMesh2Mat);
        Assert.IsFalse(emitter.IsPolarShape);
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(UltimateDefenseCsMesh2Mat);
        Assert.IsNotNull(committed);
        Assert.AreEqual(0f, committed.GetFloat("_HeLocationShape"), 1e-4f);
        Assert.AreEqual(0f, committed.GetFloat("_FullTlsShape"), 1e-4f);
    }

    static Material BakeShapeOnly(string className, string startLocationShape)
    {
        var emitter = new UcEmitterDefinition
        {
            ClassName = className,
            EmitterName = "ShapeProbe",
            StartLocationShape = startLocationShape,
            TextureReference = "Texture'LineageEffectsTextures.Particles.fx_m_t0000'",
            MaxParticles = 4,
        };
        if (startLocationShape == "1" || startLocationShape == "3")
        {
            emitter.HasSphereRadiusRange = true;
            emitter.SphereRadiusRange = new UcRange(10f, 10f);
        }

        if (startLocationShape == "2" || startLocationShape == "3")
        {
            emitter.StartLocationPolarRange = UcVectorRange.Uniform(12f);
        }

        Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(className);
        var mat = new Material(shader);
        L2EffectGeneratorMaterialConfigurator.ApplyStartLocationShapeToMaterial(mat, emitter, "shape_probe");
        return mat;
    }

    static Material BakeFullConfigure(string className, UcEmitterDefinition emitter, string effectClass)
    {
        Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(className);
        var mat = new Material(shader);
        L2EffectGeneratorMaterialConfigurator.Configure(
            mat,
            emitter,
            null,
            Texture2D.whiteTexture,
            effectClassName: effectClass);
        return mat;
    }

    static float SampleHorizontalSpreadUU(Material mat, int samples)
    {
        Vector4 theta = mat.GetVector("_PolarThetaRangeUc");
        Vector4 phi = mat.GetVector("_PolarPhiRangeUc");
        Vector4 radius = mat.GetVector("_PolarRadiusRangeUc");
        var rng = new System.Random(3115);
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        for (int i = 0; i < samples; i++)
        {
            float th = Mathf.Lerp(theta.x, theta.y, (float)rng.NextDouble());
            float ph = Mathf.Lerp(phi.x, phi.y, (float)rng.NextDouble());
            float rd = Mathf.Lerp(radius.x, radius.y, (float)rng.NextDouble());
            float sinPhi = Mathf.Sin(ph * Mathf.Deg2Rad);
            float x = rd * sinPhi * Mathf.Cos(th * Mathf.Deg2Rad);
            float y = rd * sinPhi * Mathf.Sin(th * Mathf.Deg2Rad);
            minX = Mathf.Min(minX, x);
            maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y);
            maxY = Mathf.Max(maxY, y);
        }

        return Mathf.Max(maxX - minX, maxY - minY);
    }
}

/// <summary>Refs #3115 PR1 PlayMode: polar ring width using UC-configured material (not committed .mat).</summary>
public sealed class BodyToMind3115PlayModeTests
{
    const string BodyToMindTaUc =
        "Assets/Resources/Data/Effects/bl_body_to_mind_v1157/bl_body_to_mind_ta.uc";

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Configured_body_to_mind_sprite_polar_ring_has_width()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(BodyToMindTaUc, out UcFileInfo info, out _),
            BodyToMindTaUc);
        UcEmitterDefinition sprite = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter1");
        Material mat = new Material(
            L2EffectGeneratorMaterialConfigurator.ResolveShader(sprite.ClassName));
        L2EffectGeneratorMaterialConfigurator.Configure(
            mat,
            sprite,
            null,
            Texture2D.whiteTexture,
            effectClassName: info.ClassName);
        yield return null;

        Vector4 radius = mat.GetVector("_PolarRadiusRangeUc");
        Assert.Greater(radius.x, 12f);
        Assert.AreEqual(1f, mat.GetFloat("_FullTlsShape"), 1e-3f);
        UnityEngine.Object.DestroyImmediate(mat);
    }
}