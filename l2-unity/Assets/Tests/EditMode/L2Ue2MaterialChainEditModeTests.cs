using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class L2Ue2MaterialChainEditModeTests
{
    [Test]
    public void Panner_yaw0_moves_positive_u()
    {
        var props = Props(
            "beam", "Diffuse = TexPanner'pan'\n",
            "pan", "PanRate = 0.05\nPanDirection = (Pitch=0,Yaw=0,Roll=0)\nMaterial = Texture'DE_V_pan'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("beam", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual("DE_V_pan", eval.DiffuseTexture);
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 2f);
        Assert.AreEqual(0.1f, uv.OffsetU, 1e-4f);
        Assert.AreEqual(0f, uv.OffsetV, 1e-4f);
    }

    [Test]
    public void Panner_yaw16384_moves_positive_v()
    {
        var props = Props(
            "beam", "Diffuse = TexPanner'pan'\n",
            "pan", "PanRate = 1\nPanDirection = (Pitch=0,Yaw=16384,Roll=0)\nMaterial = Texture'beamtex'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("beam", props);
        Assert.AreEqual(0, eval.Errors.Count);
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 1f);
        Assert.AreEqual(0f, uv.OffsetU, 1e-4f);
        Assert.AreEqual(1f, uv.OffsetV, 1e-4f);
    }

    [Test]
    public void Specular_panner_does_not_scroll_diffuse()
    {
        var props = Props(
            "DE_statue002_s",
            "Diffuse = Texture'De_Statue002'\nSpecular = TexPanner'DE_panner_01'\n",
            "DE_panner_01",
            "PanRate = 0.05\nPanDirection = (Pitch=0,Yaw=0,Roll=0)\nMaterial = Texture'DE_V_pan'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("DE_statue002_s", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual("De_Statue002", eval.DiffuseTexture);
        Assert.AreEqual("DE_V_pan", eval.SpecularTexture);
        L2Ue2MaterialChain.UvSample diffuse = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 2f);
        L2Ue2MaterialChain.UvSample spec = L2Ue2MaterialChain.SampleUv(eval.SpecularUv, 2f);
        Assert.AreEqual(0f, diffuse.OffsetU, 1e-5f);
        Assert.AreEqual(0.1f, spec.OffsetU, 1e-4f);
        Assert.AreEqual(0f, spec.OffsetV, 1e-4f);
    }

    [Test]
    public void Oscillator_pan_uses_sin_of_two_pi_rate_times_time()
    {
        var props = Props(
            "fire", "Diffuse = TexOscillator'osc'\n",
            "osc",
            "UOscillationRate = 2\nVOscillationRate = 0\n" +
            "UOscillationPhase = 0\nVOscillationPhase = 0\n" +
            "UOscillationAmplitude = 0.25\nVOscillationAmplitude = 0\n" +
            "UOscillationType = OT_Pan (0)\nVOscillationType = OT_Pan (0)\n" +
            "UOffset = 0\nVOffset = 0\nMaterial = Texture'flame'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("fire", props);
        Assert.AreEqual(0, eval.Errors.Count);
        // sin(2*pi*(0 + 2*t)) == 1 at t = 1/8.
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 0.125f);
        Assert.AreEqual(0.25f, uv.OffsetU, 1e-4f);
        Assert.AreEqual("flame", eval.DiffuseTexture);
    }

    [Test]
    public void Oscillator_absent_props_use_class_defaults()
    {
        // The props dump stores only non-default tags; absent keys mean the
        // Engine.u/TexOscillator.uc defaults (rate 1, phase 0, amp 0.1, OT_Pan).
        var props = Props(
            "fire", "Diffuse = TexOscillator'osc'\n",
            "osc", "UOscillationRate = 0\nMaterial = Texture'flame'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("fire", props);
        Assert.AreEqual(0, eval.Errors.Count);
        // V: sin(2*pi*t) == 1 at t = 0.25; U has rate 0 and phase 0.
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 0.25f);
        Assert.AreEqual(0f, uv.OffsetU, 1e-4f);
        Assert.AreEqual(0.1f, uv.OffsetV, 1e-4f);
    }

    [Test]
    public void Oscillator_without_stored_types_pans_like_retail_lobby_water()
    {
        // Assets/Resources/Data/Textures/FX_E_T/TexOscillator/WaterSurfaceShaderSet/
        // TexOscillator0.props.txt stores rates/phases/amps and no types.
        var props = Props(
            "water", "Diffuse = TexOscillator'wosc'\n",
            "wosc",
            "UOscillationRate = 0.1\nVOscillationRate = 0.1\n" +
            "UOscillationPhase = 0.1\nVOscillationPhase = 0.1\n" +
            "UOscillationAmplitude = 0.05\nVOscillationAmplitude = 0.05\n" +
            "Material = Texture'wate'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("water", props);
        Assert.AreEqual(0, eval.Errors.Count);
        // sin(2*pi*(0.1 + 0.1*t)) == 1 at t = 1.5.
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 1.5f);
        Assert.AreEqual(0.05f, uv.OffsetU, 1e-4f);
        Assert.AreEqual(0.05f, uv.OffsetV, 1e-4f);
    }

    [Test]
    public void Oscillator_pan_matches_the_live_ocean_s_capture()
    {
        // Original FX_E_T ocean-s: V OT_Pan rate 0.05, phase 0.3, amplitude 0.05,
        // VOffset 10. The live GetMatrix at t = 1 returned V translation 0.040451;
        // VOffset is not part of an OT_Pan translation. L2_Ue2OscAxis (GPU) is
        // the same formula.
        float scale = 1f, offset = 0f;
        L2Ue2MaterialChain.ApplyOsc(ref scale, ref offset, 0, 0.05f, 0.3f, 0.05f, 10f, 1f);
        Assert.AreEqual(0.040451f, offset, 1e-5f);
        Assert.AreEqual(1f, scale, 1e-6f);

        // OT_StretchRepeat with amplitude 0 (ocean-s U) leaves the scale at 1.
        scale = 1f; offset = 0f;
        L2Ue2MaterialChain.ApplyOsc(ref scale, ref offset, 2, 0f, 0f, 0f, 10f, 1f);
        Assert.AreEqual(1f, scale, 1e-6f);
        Assert.AreEqual(0f, offset, 1e-6f);
    }

    [Test]
    public void Triggered_oscillator_without_stored_keys_oscillates_at_defaults()
    {
        // A TexOscillatorTriggered whose every tag sits at the class default
        // stores no keys at all; the op name still carries the behavior.
        var props = Props(
            "water", "Diffuse = TexOscillatorTriggered'tosc'\n",
            "tosc", "StopAfterPeriod = 5\nMaterial = Texture'wate'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("water", props);
        Assert.AreEqual(0, eval.Errors.Count);
        // Defaults rate 1, phase 0: sin(2*pi*t) == 1 at t = 0.25.
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 0.25f);
        Assert.AreEqual(0.1f, uv.OffsetU, 1e-4f);
        Assert.AreEqual(0.1f, uv.OffsetV, 1e-4f);
    }

    [Test]
    public void Panner_without_stored_rate_uses_class_default()
    {
        // Engine.u/TexPanner.uc defaultproperties: PanRate=0.1.
        var props = Props(
            "beam", "Diffuse = TexPanner'pan'\n",
            "pan", "PanDirection = (Pitch=0,Yaw=0,Roll=0)\nMaterial = Texture'beamtex'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("beam", props);
        Assert.AreEqual(0, eval.Errors.Count);
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 2f);
        Assert.AreEqual(0.2f, uv.OffsetU, 1e-4f);
        Assert.AreEqual(0f, uv.OffsetV, 1e-4f);
    }

    [Test]
    public void Scaler_multiplies_uv_and_adds_offset()
    {
        var props = Props(
            "planks", "Diffuse = TexScaler'scale'\n",
            "scale", "UScale = 2\nVScale = 4\nUOffset = 0.25\nVOffset = -0.5\nMaterial = Texture'plank'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("planks", props);
        Assert.AreEqual(0, eval.Errors.Count);
        L2Ue2MaterialChain.UvSample uv = L2Ue2MaterialChain.SampleUv(eval.DiffuseUv, 0f);
        Assert.AreEqual(2f, uv.ScaleU, 1e-5f);
        Assert.AreEqual(4f, uv.ScaleV, 1e-5f);
        Assert.AreEqual(0.25f, uv.OffsetU, 1e-5f);
        Assert.AreEqual(-0.5f, uv.OffsetV, 1e-5f);
        Assert.IsTrue(L2Ue2MaterialChain.NeedsChainShader(eval));
    }

    [Test]
    public void Shader_slots_resolve_opacity_specular_and_self_illumination()
    {
        var props = Props(
            "statue",
            "Diffuse = Texture'body'\nOpacity = Texture'op'\nSpecular = Texture'spec'\n" +
            "SpecularityMask = Texture'mask'\nSelfIllumination = Texture'glow'\n" +
            "SelfIlluminationMask = Texture'glowmask'\nDetail = Texture'detail'\nDetailScale = 8\n" +
            "OutputBlending = OB_Normal (0)\nAlphaTest = false\nAlphaRef = 0\n" +
            "TwoSided = false\nZWrite = true\nModulateStaticLighting2X = true\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("statue", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual("body", eval.DiffuseTexture);
        Assert.AreEqual("op", eval.OpacityTexture);
        Assert.AreEqual("spec", eval.SpecularTexture);
        Assert.AreEqual("mask", eval.SpecularityMaskTexture);
        Assert.AreEqual("glow", eval.SelfIlluminationTexture);
        Assert.AreEqual("glowmask", eval.SelfIlluminationMaskTexture);
        Assert.AreEqual("detail", eval.DetailTexture);
        Assert.AreEqual(8f, eval.DetailScale, 1e-5f);
        Assert.IsTrue(L2Ue2MaterialChain.NeedsChainShader(eval));
    }

    [Test]
    public void Combiner_use_mask_without_mask_uses_material1_alpha_in_shader()
    {
        var props = Props(
            "glow", "Class=Combiner\nCombineOperation = CO_Multiply (2)\nAlphaOperation = AO_Use_Mask (0)\n"
                + "Material1 = Texture'T.glow_a'\nMaterial2 = Texture'T.glow_b'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("glow", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual(0, eval.AlphaOp);
        StringAssert.Contains(
            "_HasCombineMask > 0.5 ? mask.a : a.a",
            File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/Shaders/World/L2Ue2Chain.shader")));
    }

    [Test]
    public void Committed_de_fire_glow_combiner_matches_export_uniforms()
    {
        string texRoot = Path.Combine(Application.dataPath, "Resources/Data/Textures/FX_E_T");
        string combinerPath = Path.Combine(texRoot, "Combiner/Flameset/de_fire_glow_s.props.txt");
        string fadePath = Path.Combine(texRoot, "FadeColor/Flameset/FadeColor0.props.txt");
        Assert.IsTrue(File.Exists(combinerPath), combinerPath);
        Assert.IsTrue(File.Exists(fadePath), fadePath);
        string combinerText = File.ReadAllText(combinerPath);
        StringAssert.Contains("CO_Multiply (2)", combinerText);
        StringAssert.Contains("Material2 = FadeColor'FX_E_T.Flameset.FadeColor0'", combinerText);
        StringAssert.Contains("Modulate2X = true", combinerText);
        string fadeText = File.ReadAllText(fadePath);
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "de_fire_glow_s", combinerText },
            { "FadeColor0", fadeText },
            { "FX_E_T.Flameset.FadeColor0", fadeText },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "de_fire_glow_s", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.AreEqual(2, eval.CombineOp);
        Assert.AreEqual(0, eval.AlphaOp);
        Assert.AreEqual("FX_E_T.Flameset.de_fire_glow", eval.DiffuseTexture);
        Assert.AreEqual(L2Ue2MaterialChain.CombineMaterial2Kind.FadeColor, eval.CombineMaterial2);
        Color fadeAt2 = L2Ue2MaterialChain.SampleFadeColor(
            eval.CombineFadeColor1, eval.CombineFadeColor2, eval.CombineFadePeriod,
            eval.CombineFadePhase, eval.CombineFadeType, 2f);
        AssertCombinerApply(eval, 2f, 0f, fadeAt2);
    }

    [Test]
    public void SampleFadeColor_sinusoidal_is_between_endpoints()
    {
        var c1 = Color.red;
        var c2 = Color.blue;
        Color mid = L2Ue2MaterialChain.SampleFadeColor(c1, c2, 1f, 0f, 0, 0.3f);
        Assert.Greater(mid.r, 0f);
        Assert.Less(mid.r, 1f);
        Assert.Greater(mid.b, 0f);
        Assert.Less(mid.b, 1f);
    }

    [Test]
    public void Combiner_modulate2x_maps_combine_scale_uniform_on_multiply()
    {
        var props = Props(
            "glow", "Class=Combiner\nCombineOperation = CO_Multiply (2)\n"
                + "Material1 = Texture'T.glow_a'\nMaterial2 = Texture'T.glow_b'\nModulate2X = true\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("glow", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        AssertCombinerApply(eval, 2f, 0f);
    }

    [Test]
    public void Combiner_modulate4x_maps_combine_scale_uniform()
    {
        var props = Props(
            "glow", "Class=Combiner\nCombineOperation = CO_Multiply (2)\n"
                + "Material1 = Texture'T.glow_a'\nMaterial2 = Texture'T.glow_b'\nModulate4X = true\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("glow", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        AssertCombinerApply(eval, 4f, 0f);
    }

    [Test]
    public void Combiner_invert_mask_sets_invert_uniform()
    {
        var props = Props(
            "blend", "Class=Combiner\nCombineOperation = CO_AlphaBlend_With_Mask (5)\nAlphaOperation = AO_Use_Mask (0)\n"
                + "Material1 = Texture'T.m1'\nMaterial2 = Texture'T.m2'\nMask = Texture'T.mask'\n"
                + "InvertMask = true\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("blend", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.AreEqual(5, eval.CombineOp);
        AssertCombinerApply(eval, 1f, 1f);
    }

    [Test]
    public void Qualified_texture_reference_resolves_by_root_package_not_group_alias()
    {
        var names = new List<string> { "de_fire_glow" };
        var packages = new List<string> { "FX_E_T" };
        var paths = new List<string> { "Data/Textures/FX_E_T/de_fire_glow" };
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(
            names, packages, paths, "FX_E_T.Flameset.de_fire_glow", errors, "de_fire_glow_s");
        Assert.AreEqual("Data/Textures/FX_E_T/de_fire_glow", picked);
        Assert.AreEqual(0, errors.Count);
    }

    [Test]
    public void Shine_outer_import_resolves_in_props_own_utx_when_material_context_is_qualified()
    {
        // Two packages share the short name; dev compared material context to the full
        // package.shader string and would error ambiguous (not the single-match shortcut).
        var names = new List<string> { "azit_A_flag003", "azit_A_flag003" };
        var packages = new List<string> { "other_pkg", "azit_a_t" };
        var paths = new List<string>
        {
            "Data/Textures/other_pkg/azit_A_flag003",
            "Data/Textures/azit_a_t/azit_A_flag003",
        };
        var errors = new List<string>();
        const string materialContext = "azit_a_t.z_flag003";
        string picked = L2Ue2MaterialApply.PickTexturePath(
            names, packages, paths, "Shine.azit_A_flag003", errors, materialContext);
        Assert.AreEqual("Data/Textures/azit_a_t/azit_A_flag003", picked, string.Join("; ", errors));
        Assert.AreEqual(0, errors.Count);
    }

    [Test]
    public void Bare_shine_texture_short_name_resolves_in_props_own_utx_when_material_context_is_qualified()
    {
        var names = new List<string> { "eva_1", "eva_1" };
        var packages = new List<string> { "other_pkg", "innadrile_eva_watergarden_t" };
        var paths = new List<string>
        {
            "Data/Textures/other_pkg/eva_1",
            "Data/Textures/innadrile_eva_watergarden_t/eva_1",
        };
        var errors = new List<string>();
        const string materialContext = "innadrile_eva_watergarden_t.eva_1_m";
        string picked = L2Ue2MaterialApply.PickTexturePath(
            names, packages, paths, "eva_1", errors, materialContext);
        Assert.AreEqual("Data/Textures/innadrile_eva_watergarden_t/eva_1", picked, string.Join("; ", errors));
        Assert.AreEqual(0, errors.Count);
    }

    [Test]
    public void Combiner_multiply_errors_when_material2_is_none()
    {
        var props = Props(
            "glow_gap",
            "Class=Combiner\nCombineOperation = CO_Multiply (2)\n"
                + "Material1 = Texture'T.glow_a'\nMaterial2 = None\n");
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => L2Ue2MaterialChain.Evaluate("glow_gap", props));
        StringAssert.Contains("glow_gap", ex.Message);
        StringAssert.Contains("Material2 missing", ex.Message);
    }

    [Test]
    public void Combiner_rejects_fade_color_on_material1()
    {
        var props = Props(
            "bad",
            "Class=Combiner\nCombineOperation = CO_Multiply (2)\n"
                + "Material1 = FadeColor'fade'\nMaterial2 = Texture'tex'\n",
            "fade", "Class=FadeColor\nColor1 = (B=0,G=0,R=0,A=255)\nColor2 = (B=255,G=255,R=255,A=255)\n",
            "tex", "ignored\n");
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => L2Ue2MaterialChain.Evaluate("bad", props));
        StringAssert.Contains("Material1 FadeColor is not supported", ex.Message);
    }

    [Test]
    public void Combiner_nested_combiner_on_material2_keeps_inner_combine_texture()
    {
        var props = Props(
            "outer",
            "Class=Combiner\nCombineOperation = CO_Multiply (2)\n"
                + "Material1 = Texture'Pkg.a'\nMaterial2 = Combiner'inner'\n",
            "inner",
            "CombineOperation = CO_Multiply (2)\nMaterial1 = Texture'Pkg.b'\nMaterial2 = Texture'Pkg.c'\n");
        var eval = L2Ue2MaterialChain.Evaluate("outer", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.AreEqual("Pkg.a", eval.DiffuseTexture);
        Assert.AreEqual("Pkg.c", eval.CombineTexture);
    }

    [Test]
    public void Material_chain_cycle_throws()
    {
        var props = Props(
            "loop",
            "Diffuse = TexPanner'a'\n",
            "a", "Material = TexPanner'b'\n",
            "b", "Material = TexPanner'a'\n");
        Assert.Throws<InvalidOperationException>(() => L2Ue2MaterialChain.Evaluate("loop", props));
    }

    [Test]
    public void Combiner_multiply_reads_both_materials_and_mask()
    {
        var props = Props(
            "water", "Diffuse = Combiner'mix'\nOutputBlending = OB_Translucent (3)\n",
            "mix",
            "CombineOperation = CO_Multiply (2)\nAlphaOperation = AO_Multiply (1)\n" +
            "Material1 = Texture'water_a'\nMaterial2 = Texture'water_b'\nMask = Texture'water_m'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("water", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual(2, eval.CombineOp);
        Assert.AreEqual(1, eval.AlphaOp);
        Assert.AreEqual("water_a", eval.DiffuseTexture);
        Assert.AreEqual("water_b", eval.CombineTexture);
        Assert.AreEqual("water_m", eval.CombineMaskTexture);
        Assert.AreEqual(1, eval.SrcBlend);
        Assert.AreEqual(1, eval.DstBlend);
        AssertCombinerApply(eval, 1f, 0f);
    }

    [Test]
    public void FinalBlend_brighten_sets_additive_and_alpha_test()
    {
        var props = Props(
            "leaf",
            "FrameBufferBlending = FB_Brighten (6)\nZWrite = false\nAlphaTest = true\nAlphaRef = 128\n" +
            "TwoSided = true\nMaterial = Shader'leaf_sh'\n",
            "leaf_sh", "Diffuse = Texture'leaftex'\nOutputBlending = OB_Normal (0)\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("leaf", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual("leaftex", eval.DiffuseTexture);
        Assert.AreEqual("FB_Brighten", eval.FrameBufferBlending);
        Assert.AreEqual(1, eval.SrcBlend);
        Assert.AreEqual(6, eval.DstBlend);
        Assert.IsTrue(eval.AlphaTest);
        Assert.AreEqual(128, eval.AlphaRef);
        Assert.IsTrue(eval.TwoSided);
        Assert.IsFalse(eval.ZWrite);
    }

    [Test]
    public void EnvMap_camera_space_is_recorded()
    {
        var props = Props(
            "metal", "Specular = TexEnvMap'env'\nDiffuse = Texture'metaltex'\n",
            "env", "EnvMapType = EM_CameraSpace (1)\nMaterial = Texture'cube'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("metal", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual("cube", eval.EnvTexture);
        Assert.AreEqual(1, eval.EnvMapType);
        Assert.AreEqual("metaltex", eval.DiffuseTexture);
    }

    [Test]
    public void EnvMap_camera_space_explicit_envmap_texcoords_do_not_error()
    {
        var props = Props(
            "statue_spm",
            "Specular = TexEnvMap'env'\nDiffuse = Texture'diffuse'\n",
            "env",
            "EnvMapType = EM_CameraSpace (1)\n"
            + "TexCoordSource = TCS_CameraEnvMapCoords (11)\n"
            + "TexCoordCount = TCN_3DCoords (1)\n"
            + "Material = Cubemap'statue_cube'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("statue_spm", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.AreEqual("statue_cube", eval.EnvTexture);
    }

    [Test]
    public void Unknown_op_logs_material_and_op()
    {
        var props = Props("spinmat", "Diffuse = TexMatrix'spin'\n");
        LogAssert.Expect(LogType.Error, "[Ue2Material] material spinmat op TexMatrix 'spin' unknown op");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("spinmat", props);
        Assert.AreEqual(1, eval.Errors.Count);
        Assert.IsTrue(eval.Errors[0].Contains("TexMatrix"));
        Assert.IsTrue(eval.Errors[0].Contains("spinmat"));
    }

    [Test]
    public void Unknown_property_logs_material_and_op()
    {
        var props = Props("brickmat", "Diffuse = Texture'brick'\nNotARealProp = 1\n");
        LogAssert.Expect(LogType.Error, "[Ue2Material] material brickmat op Shader property NotARealProp unknown");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("brickmat", props);
        Assert.AreEqual(1, eval.Errors.Count);
    }

    [Test]
    public void Missing_panner_props_logs_material_and_op()
    {
        var props = Props("statue", "Specular = TexPanner'DE_panner_01'\nDiffuse = Texture'De_Statue002'\n");
        LogAssert.Expect(LogType.Error,
            "[Ue2Material] material statue op TexPanner 'DE_panner_01' missing props (index "
            + L2TwoSidedMaterials.PropsIndexRelative + ")");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("statue", props);
        Assert.AreEqual("De_Statue002", eval.DiffuseTexture);
        Assert.IsNull(eval.SpecularTexture);
        Assert.AreEqual(1, eval.Errors.Count);
    }

    [Test]
    public void Committed_statue_shader_names_the_missing_panner()
    {
        string path = Path.Combine(Application.dataPath, "Resources/Data/Textures/oren_dev_t/Shader/DE_statue002_s.props.txt");
        Assert.IsTrue(File.Exists(path), path);
        IReadOnlyDictionary<string, string> props =
            L2TwoSidedMaterials.RequirePackageChainProps("oren_dev_t", "DE_statue002_s");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("oren_dev_t", "DE_statue002_s", props);
        Assert.AreEqual("oren_dev_t.De_Statue002", eval.DiffuseTexture);
        Assert.AreEqual("oren_dev_t.DE_V_cube_mask01", eval.SpecularityMaskTexture);
        Assert.IsTrue(L2Ue2MaterialChain.NeedsChainShader(eval));
        Assert.AreEqual(0, eval.Errors.Count);
    }

    [Test]
    public void Committed_masked_shader_has_no_errors()
    {
        string path = Path.Combine(Application.dataPath, "Resources/Data/Textures/V_Obj_T/Shader/O_rope_L01.props.txt");
        Assert.IsTrue(File.Exists(path), path);
        IReadOnlyDictionary<string, string> props =
            L2TwoSidedMaterials.RequirePackageChainProps("V_Obj_T", "O_rope_L01");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("V_Obj_T", "O_rope_L01", props);
        Assert.AreEqual(0, eval.Errors.Count);
        Assert.AreEqual("V_Obj_T.Speaking_Town_T.O_rope_L", eval.DiffuseTexture);
        Assert.AreEqual("OB_Masked", eval.OutputBlending);
        Assert.IsTrue(eval.AlphaTest);
        Assert.AreEqual(127, eval.AlphaRef, "UE2 D3D9 OB_Masked uses AlphaRef 0x7F when props dump AlphaRef=0");
        Assert.IsTrue(eval.TwoSided);
        Assert.IsFalse(eval.ZWrite);
    }

    [Test]
    public void Texture_index_uses_the_only_match_and_errors_when_ambiguous()
    {
        var names = new List<string> { "O_rope_L", "shared", "shared" };
        var packages = new List<string> { "V_Obj_T", "A", "B" };
        var paths = new List<string> { "Data/Textures/V_Obj_T/O_rope_L", "Data/Textures/A/shared", "Data/Textures/B/shared" };
        var errors = new List<string>();
        string unique = L2Ue2MaterialApply.PickTexturePath(names, packages, paths, "Speaking_Town_T.O_rope_L", errors, "O_rope_L01");
        Assert.AreEqual("Data/Textures/V_Obj_T/O_rope_L", unique);
        Assert.AreEqual(0, errors.Count);

        string picked = L2Ue2MaterialApply.PickTexturePath(names, packages, paths, "A.shared", errors, "mat");
        Assert.AreEqual("Data/Textures/A/shared", picked);
        Assert.AreEqual(0, errors.Count);

        string ambiguous = L2Ue2MaterialApply.PickTexturePath(names, packages, paths, "shared", errors, "mat");
        Assert.IsNull(ambiguous);
        Assert.AreEqual(1, errors.Count);
        Assert.IsTrue(errors[0].Contains("ambiguous"));
        Assert.IsTrue(errors[0].Contains("mat"));

        errors.Clear();
        string missing = L2Ue2MaterialApply.PickTexturePath(names, packages, paths, "nope", errors, "mat");
        Assert.IsNull(missing);
        Assert.IsTrue(errors[0].Contains("missing"));
    }

    [Test]
    public void Texture_index_resolves_inner_utx_package_group_to_flat_import()
    {
        var names = new List<string> { "hope_gray09" };
        var packages = new List<string> { "dion_punish_t" };
        var paths = new List<string> { "Data/Textures/dion_punish_t/hope_gray09" };
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(
            names, packages, paths, "dion_punish_t.execution_tx.hope_gray09", errors, "dion_punish_t");
        Assert.AreEqual("Data/Textures/dion_punish_t/hope_gray09", picked);
        Assert.AreEqual(0, errors.Count);
    }

    [Test]
    public void Chain_does_not_upgrade_sky_or_terrain_shaders()
    {
        Assert.IsFalse(L2Ue2MaterialChain.CanUpgradeShader("L2/Sky/Cloud"));
        Assert.IsFalse(L2Ue2MaterialChain.CanUpgradeShader("Hidden/L2/SkyBackdrop"));
        Assert.IsFalse(L2Ue2MaterialChain.CanUpgradeShader("L2/World/TerrainBaseModulate2X"));
        Assert.IsFalse(L2Ue2MaterialChain.CanUpgradeShader("L2/World/WaterModulate2X"));
        Assert.IsFalse(L2Ue2MaterialChain.CanUpgradeShader("L2/UI/BitmapFontScreenSpace"));
        Assert.IsTrue(L2Ue2MaterialChain.CanUpgradeShader("Standard"));
        Assert.IsTrue(L2Ue2MaterialChain.CanUpgradeShader("L2/World/StaticMeshModulate2X"));
    }

    [Test]
    public void Chain_refuses_a_diffuse_from_another_package()
    {
        var names = new List<string> { "Cloud_Final01", "grass010" };
        var packages = new List<string> { "L2_Skies", "field_deco_T" };
        Assert.IsTrue(L2Ue2MaterialApply.TexturePackageAgrees(
            "Cloud_Final01", "L2_Skies.Cloud_Final01", names, packages, out _));
        Assert.IsFalse(L2Ue2MaterialApply.TexturePackageAgrees(
            "Cloud_Final01", "field_deco_T.grass010", names, packages, out string detail));
        Assert.IsTrue(detail.Contains("L2_Skies"));
        Assert.IsTrue(detail.Contains("field_deco_T"));
        Assert.IsTrue(L2Ue2MaterialApply.TexturePackageAgrees(
            null, "field_deco_T.grass010", names, packages, out _));
    }

    [Test]
    public void Alpha_test_grass_on_static_mesh_modulate2x_keeps_shader_and_clip()
    {
        string propsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/field_deco_T/Shader/grass05_1.props.txt");
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "grass05_1", File.ReadAllText(propsPath) },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("grass05_1", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.IsTrue(eval.AlphaTest);
        const string wantShader = L2Ue2MaterialApply.TreeLeafShaderName;
        Shader shader = Shader.Find(wantShader);
        Assert.IsNotNull(shader, wantShader + " missing");
        var material = new Material(shader);
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, "field_deco_T");
            Assert.AreEqual(wantShader, material.shader.name);
            Assert.IsTrue(L2Ue2MaterialApply.TryGetAlphaClipThreshold(material, out float threshold), wantShader + " clip threshold");
            Assert.AreEqual(10f / 255f, threshold, 1e-5f);
            Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), material.renderQueue);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Alpha_test_swaps_stock_lit_to_tree_leaf_modulate2x()
    {
        const string mat = "gludio_tree6_leaf_1";
        string propsPath = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/gludio_tree_t/Shader/" + mat + ".props.txt");
        Assert.IsTrue(File.Exists(propsPath), propsPath);
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { mat, File.ReadAllText(propsPath) },
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(mat, props);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Shader leafShader = Shader.Find(L2Ue2MaterialApply.TreeLeafShaderName);
        Assert.IsNotNull(lit);
        Assert.IsNotNull(leafShader, L2Ue2MaterialApply.TreeLeafShaderName + " missing");
        var material = new Material(lit);
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, "gludio_tree_t");
            Assert.AreEqual(L2Ue2MaterialApply.TreeLeafShaderName, material.shader.name);
            Assert.AreEqual(10f / 255f, material.GetFloat("_Cutoff"), 1e-5f);
            Assert.AreEqual(L2TwoSidedMaterials.CullBack, material.GetFloat("_Cull"));
            Assert.AreEqual(L2Ue2MaterialApply.RenderQueueFor(eval), material.renderQueue);
            Assert.AreEqual(1f, material.GetFloat(L2Ue2MaterialApply.TreatAsTwoSidedProperty), 1e-5f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void TreatAsTwoSided_is_lighting_only_and_does_not_change_cull()
    {
        const string pkg = "gludio_tree_t";
        const string shaderName = "gludio_tree6_leaf_1";
        IReadOnlyDictionary<string, string> chain =
            L2TwoSidedMaterials.RequirePackageChainProps(pkg, shaderName);
        string body = chain.TryGetValue(shaderName, out string stored) ? stored : null;
        Assert.IsNotNull(body);
        string patched = body.Replace("TwoSided = true", "TwoSided = false")
            + "\nTreatAsTwoSided = true\n";
        var props = new Dictionary<string, string>(chain, StringComparer.OrdinalIgnoreCase)
        {
            [shaderName] = patched,
        };
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(pkg, shaderName, props);
        Assert.IsFalse(eval.TwoSided);
        Assert.IsTrue(eval.TreatAsTwoSided);
        Shader leafShader = Shader.Find(L2Ue2MaterialApply.TreeLeafShaderName);
        Assert.IsNotNull(leafShader, L2Ue2MaterialApply.TreeLeafShaderName + " missing");
        var material = new Material(leafShader);
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, pkg);
            Assert.AreEqual(L2TwoSidedMaterials.CullBack, material.GetFloat("_Cull"));
            Assert.AreEqual(1f, material.GetFloat(L2Ue2MaterialApply.TreatAsTwoSidedProperty), 1e-5f);
            Assert.AreEqual(1f, material.GetFloat("_ZWrite"), 1e-5f);
            if (L2Ue2MaterialApply.IsBlended(eval))
            {
                Assert.AreEqual(5f, material.GetFloat("_SrcBlend"), 1e-5f);
                Assert.AreEqual(10f, material.GetFloat("_DstBlend"), 1e-5f);
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue);
            }
            else
            {
                Assert.AreEqual(1f, material.GetFloat("_SrcBlend"), 1e-5f);
                Assert.AreEqual(0f, material.GetFloat("_DstBlend"), 1e-5f);
                Assert.AreEqual(10f / 255f, material.GetFloat("_Cutoff"), 1e-5f);
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.AlphaTest, material.renderQueue);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Opacity_plus_alpha_test_maps_to_alpha_blend_and_transparent_queue()
    {
        // The shape of every tree leaf in the dumps (speaking_tree_t/msdzleaf1_1): OB_Normal,
        // Opacity = the diffuse texture, AlphaTest, AlphaRef 0, ZWrite, TwoSided.
        const string treePkg = "gludio_tree_t";
        const string treeShader = "gludio_tree6_leaf_1";
        IReadOnlyDictionary<string, string> treeChain =
            L2TwoSidedMaterials.RequirePackageChainProps(treePkg, treeShader);
        var leaf = L2Ue2MaterialChain.Evaluate(treePkg, treeShader, treeChain);
        Assert.AreEqual(0, leaf.Errors.Count, string.Join("; ", leaf.Errors));
        Assert.AreEqual(5, leaf.SrcBlend, "SrcAlpha");
        Assert.AreEqual(10, leaf.DstBlend, "OneMinusSrcAlpha");
        Assert.IsTrue(L2Ue2MaterialApply.IsBlended(leaf));
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, L2Ue2MaterialApply.RenderQueueFor(leaf));

        Shader leafShader = Shader.Find(L2Ue2MaterialApply.TreeLeafShaderName);
        Assert.IsNotNull(leafShader, L2Ue2MaterialApply.TreeLeafShaderName + " missing");
        var material = new Material(leafShader);
        try
        {
            L2Ue2MaterialApply.Apply(material, leaf, 0f, _ => null, treePkg);
            Assert.AreEqual(5f, material.GetFloat("_SrcBlend"), 1e-5f);
            Assert.AreEqual(10f, material.GetFloat("_DstBlend"), 1e-5f);
            Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }

        // OB_Masked is a pure cutout and stays unblended.
        var masked = L2Ue2MaterialChain.Evaluate("m", Props("m",
            "Diffuse = Texture'T.m'\nOpacity = Texture'T.m'\nOutputBlending = OB_Masked (1)\nAlphaRef = 128\n"));
        Assert.AreEqual(1, masked.SrcBlend);
        Assert.AreEqual(0, masked.DstBlend);
        // An Opacity on OB_Normal blends with or without AlphaTest (UDN Shader "Opacity").
        var opacityOnly = L2Ue2MaterialChain.Evaluate("o", Props("o",
            "Diffuse = Texture'T.o'\nOpacity = Texture'T.o'\nOutputBlending = OB_Normal (0)\nAlphaTest = false\n"));
        Assert.AreEqual(5, opacityOnly.SrcBlend);
        Assert.AreEqual(10, opacityOnly.DstBlend);
    }

    [Test]
    public void Queue_follows_blend_then_alpha_test_then_opaque()
    {
        var blended = L2Ue2MaterialChain.Evaluate("b", Props("b",
            "Diffuse = Texture'T.b'\nOutputBlending = OB_Translucent (3)\nAlphaTest = true\nAlphaRef = 10\n"));
        var cutout = L2Ue2MaterialChain.Evaluate("c", Props("c",
            "Diffuse = Texture'T.c'\nOutputBlending = OB_Normal (0)\nAlphaTest = true\nAlphaRef = 10\nZWrite = false\n"));
        var solid = L2Ue2MaterialChain.Evaluate("s", Props("s",
            "Diffuse = Texture'T.s'\nOutputBlending = OB_Normal (0)\nAlphaTest = false\n"));
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, L2Ue2MaterialApply.RenderQueueFor(blended));
        // ZWrite=false must not move an opaque cutout into Transparent.
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.AlphaTest, L2Ue2MaterialApply.RenderQueueFor(cutout));
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Geometry, L2Ue2MaterialApply.RenderQueueFor(solid));
    }

    [Test]
    public void ColorModifier_nested_shader_preserves_opacity_and_pan()
    {
        var props = Props(
            "Cloud_Final", "Class=ColorModifier\nColor=(R=-1,G=-64,B=-105,A=-1)\n"
                + "RenderTwoSided=False\nAlphaBlend=True\nMaterial=Shader'Shaders.Cloud'\n",
            "Shaders.Cloud", "Class=Shader\nDiffuse=TexPanner'Shaders.TexPanner0'\n"
                + "Opacity=TexPanner'Shaders.TexPanner0'\n",
            "Shaders.TexPanner0", "Class=TexPanner\nPanRate=0.002\n"
                + "Material=Texture'l2_skies.WhiteCloud'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("Cloud_Final", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.AreEqual("l2_skies.WhiteCloud", eval.DiffuseTexture);
        Assert.AreEqual("l2_skies.WhiteCloud", eval.OpacityTexture);
        Assert.AreEqual(5, eval.SrcBlend);
        Assert.AreEqual(10, eval.DstBlend);
        Assert.AreEqual(192f / 255f, eval.Color.g, 1e-5f);
        Assert.AreEqual(0.002f, eval.DiffuseUv.PanU, 1e-5f);
    }

    [Test]
    public void ColorModifier_unsigned_color_and_opaque_alpha_false()
    {
        var props = Props(
            "SkybackgroundColor", "Class=ColorModifier\nColor=(R=0,G=-106,B=-50,A=-1)\n"
                + "RenderTwoSided=False\nAlphaBlend=False\nMaterial=Texture'l2_skies.WhiteChip'\n");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("SkybackgroundColor", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.AreEqual("l2_skies.WhiteChip", eval.DiffuseTexture);
        Assert.AreEqual(0f, eval.Color.r, 1e-5f);
        Assert.AreEqual(150f / 255f, eval.Color.g, 1e-5f);
        Assert.AreEqual(206f / 255f, eval.Color.b, 1e-5f);
        Assert.AreEqual(1f, eval.Color.a, 1e-5f);
        Assert.AreEqual(1, eval.SrcBlend);
        Assert.AreEqual(0, eval.DstBlend);
    }

    [Test]
    public void Original_l2_skies_resolves_all_three_fake_backdrop_materials()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath,
            "../docs/interlude-ref/world/env/l2_skies.json"));
        var props = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        L2SkyBackdropMaterial.LoadJson(json, props);

        L2Ue2MaterialChain.Eval haze = L2Ue2MaterialChain.Evaluate(
            "L2_Skies.Shaders.HazeRing_Final", props);
        Assert.AreEqual(0, haze.Errors.Count, string.Join("\n", haze.Errors));
        Assert.AreEqual("L2_Skies.Textures.WhiteRing", haze.DiffuseTexture);
        Assert.AreEqual(512, haze.DiffuseUSize);
        Assert.AreEqual(128, haze.DiffuseVSize);
        Assert.AreEqual("L2_Skies.Textures.WhiteRing", haze.OpacityTexture);
        Assert.AreEqual(5, haze.SrcBlend);
        Assert.AreEqual(10, haze.DstBlend);
        Assert.AreEqual(228f / 255f, haze.Color.g, 1e-5f);

        L2Ue2MaterialChain.Eval clouds = L2Ue2MaterialChain.Evaluate(
            "L2_Skies.Shaders.Cloud_Final", props);
        Assert.AreEqual(0, clouds.Errors.Count, string.Join("\n", clouds.Errors));
        Assert.AreEqual("L2_Skies.Textures.WhiteCloud", clouds.DiffuseTexture);
        Assert.AreEqual(1024, clouds.DiffuseUSize);
        Assert.AreEqual(1024, clouds.DiffuseVSize);
        Assert.AreEqual("L2_Skies.Textures.WhiteCloud", clouds.OpacityTexture);
        Assert.AreEqual(5, clouds.SrcBlend);
        Assert.AreEqual(10, clouds.DstBlend);
        Assert.AreEqual(0.002f, clouds.DiffuseUv.PanU, 1e-5f);

        L2Ue2MaterialChain.Eval background = L2Ue2MaterialChain.Evaluate(
            "L2_Skies.Shaders.SkybackgroundColor", props);
        Assert.AreEqual(0, background.Errors.Count, string.Join("\n", background.Errors));
        Assert.AreEqual("L2_Skies.Textures.WhiteChip", background.DiffuseTexture);
        Assert.AreEqual(1, background.SrcBlend);
        Assert.AreEqual(0, background.DstBlend);
        Assert.AreEqual(150f / 255f, background.Color.g, 1e-5f);
        Assert.AreEqual(206f / 255f, background.Color.b, 1e-5f);
    }

    [Test]
    public void Sky_zone_actor_draw_scale_does_not_scale_the_child_scene()
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath,
            "Resources/Data/Maps/l2_lobby/Meta/LoginVista.json"));
        L2LoginVistaFile vista = L2LoginVistaPose.Parse(json);
        Assert.IsNotNull(vista.skyZone);
        Assert.AreEqual(0.2f, vista.skyZone.actorDrawScaleNotGeometry, 1e-5f);
        Vector3 camera = new Vector3(4539f, -127f, -158f);
        Vector3 anchor = new Vector3(vista.skyZone.location.y,
            vista.skyZone.location.z, vista.skyZone.location.x) / L2WorldUnits.UuPerMeter;
        Vector3 actual = L2SkyBackdropRuntime.SkyShellPosition(camera, anchor);
        Assert.AreEqual(anchor.magnitude, Vector3.Distance(camera, actual), 0.001f);
        // The full original SkyZone, not a shell pulled close by DrawScale=0.2.
        Assert.Greater(Vector3.Distance(camera, actual), 4500f);
    }

    [Test]
    public void Login_fern_opacity_without_alpha_test_and_zwrite_off_maps_to_alpha_blend()
    {
        // Committed original dumps of the login lobby ferns (lobby-pack field_deco_T/Shader):
        // OB_Normal, Opacity = the diffuse texture, AlphaTest false, ZWrite false, TwoSided.
        var expectedShaderByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "dion_grass011_1", L2Ue2MaterialApply.TreeLeafShaderName },
            { "Aden_gardengrass006_1", L2Ue2MaterialApply.TreeLeafShaderName },
            { "Aden_mirror_grass01_1", L2Ue2MaterialApply.TreeLeafShaderName },
        };
        foreach (string name in expectedShaderByName.Keys)
        {
            string path = Path.Combine(Application.dataPath,
                "Resources/Data/Textures/field_deco_T/Shader/" + name + ".props.txt");
            Assert.IsTrue(File.Exists(path), "props missing: " + path);
            var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { name, File.ReadAllText(path) },
            };
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
            Assert.AreEqual(0, eval.Errors.Count, name + ": " + string.Join("; ", eval.Errors));
            Assert.AreEqual("OB_Normal", eval.OutputBlending, name);
            Assert.IsFalse(eval.AlphaTest, name);
            Assert.IsTrue(eval.HasZWrite && !eval.ZWrite, name);
            Assert.IsFalse(string.IsNullOrEmpty(eval.OpacityTexture), name);
            Assert.AreEqual(5, eval.SrcBlend, name + " SrcAlpha");
            Assert.AreEqual(10, eval.DstBlend, name + " OneMinusSrcAlpha");
            Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent,
                L2Ue2MaterialApply.RenderQueueFor(eval), name);

            string wantShader = expectedShaderByName[name];
            Shader startShader = Shader.Find(wantShader);
            Assert.IsNotNull(startShader, wantShader + " missing");
            var material = new Material(startShader);
            try
            {
                material.SetFloat("_Cutoff", 0.5f);
                L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, "field_deco_T");
                Assert.AreEqual(wantShader, material.shader.name, name);
                if (L2Ue2MaterialApply.IsGrassShader(material.shader))
                {
                    // Shader Graphs/L2Grass exposes wind/clip, not the Modulate2X blend property block.
                    Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue, name);
                    Assert.AreEqual(L2Ue2MaterialApply.RenderTypeFor(eval), material.GetTag("RenderType", false), name);
                }
                else
                {
                    Assert.AreEqual(5f, material.GetFloat("_SrcBlend"), 1e-5f, name);
                    Assert.AreEqual(10f, material.GetFloat("_DstBlend"), 1e-5f, name);
                    Assert.AreEqual(0f, material.GetFloat("_ZWrite"), 1e-5f, name);
                    Assert.AreEqual(0f, material.GetFloat("_Cutoff"), 1e-5f, name + " no AlphaTest: clip only alpha 0");
                    Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue, name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        // Same shape with ZWrite on blends the same way: ZWrite is depth state, not the blend switch.
        var solid = L2Ue2MaterialChain.Evaluate("s", Props("s",
            "Diffuse = Texture'T.s'\nOpacity = Texture'T.s'\nOutputBlending = OB_Normal (0)\n"
            + "ZWrite = true\nAlphaTest = false\n"));
        Assert.AreEqual(5, solid.SrcBlend);
        Assert.AreEqual(10, solid.DstBlend);
        // No Opacity slot: nothing to blend.
        var plain = L2Ue2MaterialChain.Evaluate("p", Props("p",
            "Diffuse = Texture'T.p'\nOutputBlending = OB_Normal (0)\nZWrite = true\nAlphaTest = false\n"));
        Assert.AreEqual(1, plain.SrcBlend);
        Assert.AreEqual(0, plain.DstBlend);
    }

    [Test]
    public void Login_indecotree_leaf_card_with_zwrite_and_no_alpha_test_is_alpha_blended()
    {
        // Primitive_INDecotree_02_1 (login forest InDecotree002/003 leaf cards): OB_Normal, Opacity = the
        // diffuse (74% of its texels have alpha < 10), AlphaTest false, ZWrite true. It drew as an
        // opaque rectangle while the blend was keyed on AlphaTest / ZWrite=false.
        const string name = "Primitive_INDecotree_02_1";
        string path = Path.Combine(Application.dataPath,
            "Resources/Data/Textures/Primitive_FieldOBJ_T/Shader/" + name + ".props.txt");
        Assert.IsTrue(File.Exists(path), "props missing: " + path);
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, Props(name, File.ReadAllText(path)));
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.IsFalse(eval.AlphaTest);
        Assert.IsTrue(eval.HasZWrite && eval.ZWrite);
        Assert.AreEqual(5, eval.SrcBlend);
        Assert.AreEqual(10, eval.DstBlend);
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, L2Ue2MaterialApply.RenderQueueFor(eval));
    }

    [Test]
    public void Every_self_contained_opacity_shader_in_the_corpus_is_alpha_blended_unless_masked()
    {
        // Guard over every committed Shader dump that carries its own Opacity slot: the blend follows
        // Opacity + OutputBlending only. A second rule keyed on ZWrite / AlphaTest fails here by name.
        string root = Path.Combine(Application.dataPath, "Resources/Data/Textures");
        int checkedShaders = 0;
        // This guard is about the blend only. The chain logs (and records in Eval.Errors) every modifier whose props are
        // missing from the corpus, e.g. aden_fall01sh TexPanner 'fallwater.elf_water_01'; that data gap is not a blend bug.
        bool previousIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
        foreach (string file in Directory.GetFiles(root, "*.props.txt", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            if (!Regex.IsMatch(text, @"^Opacity = Texture'", RegexOptions.Multiline)
                || !Regex.IsMatch(text, @"^OutputBlending = OB_Normal", RegexOptions.Multiline)
                || !Regex.IsMatch(text, @"^Diffuse = Texture'", RegexOptions.Multiline))
                continue;
            string name = Path.GetFileName(file);
            name = name.Substring(0, name.Length - ".props.txt".Length);
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, Props(name, text));
            Assert.AreEqual(5, eval.SrcBlend, name + " (" + file + "): Opacity on OB_Normal must be SrcAlpha");
            Assert.AreEqual(10, eval.DstBlend, name + " (" + file + "): Opacity on OB_Normal must be OneMinusSrcAlpha");
            checkedShaders++;
        }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previousIgnore;
        }
        Assert.Greater(checkedShaders, 400, "expected the ~500 Opacity shaders of the corpus under " + root);
    }

    [Test]
    public void Talking_island_house_upper_wall_sp_v_wall07b_light_writes_depth()
    {
        // #2609: SI_V_S.SI_H01_Rf (StaticMeshActor255 in 17_25) uses SI_V_T.sp_v_wall07b_light
        // for the upper floor walls. Its UE2 Shader dump has OutputBlending=OB_Normal, Opacity=None,
        // AlphaTest=false, ZWrite=false (UShader default). Leaving _ZWrite=0 on an opaque Geometry
        // material caused later-drawn interior rafters and background to overwrite the wall pixels.
        IReadOnlyDictionary<string, string> props =
            L2TwoSidedMaterials.RequirePackageChainProps("SI_V_T", "sp_v_wall07b_light");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("SI_V_T", "sp_v_wall07b_light", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        Assert.AreEqual("OB_Normal", eval.OutputBlending);
        Assert.IsFalse(eval.AlphaTest);
        Assert.AreEqual(1, eval.SrcBlend);
        Assert.AreEqual(0, eval.DstBlend);
        Assert.IsTrue(eval.ZWrite, "opaque OB_Normal Shader must write depth (D3DRS_ZWRITEENABLE=TRUE)");
        Assert.AreEqual("Opaque", L2Ue2MaterialApply.RenderTypeFor(eval));
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Geometry, L2Ue2MaterialApply.RenderQueueFor(eval));

        Shader chain = Shader.Find(L2Ue2MaterialChain.ChainShaderName);
        Assert.IsNotNull(chain, L2Ue2MaterialChain.ChainShaderName + " missing");
        var material = new Material(chain);
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, "SI_V_T");
            Assert.AreEqual(1f, material.GetFloat("_ZWrite"), 1e-5f,
                "Apply must write _ZWrite=1 for opaque OB_Normal sp_v_wall07b_light");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }

        // Verify the committed .mat assets for every material slot of SI_V_S.SI_H01_Rf write depth.
        string meshPropsPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/StaticMeshes/SI_V_S/StaticMesh/SI_H01_Rf.props.txt");
        Assert.IsTrue(File.Exists(meshPropsPath), "missing " + meshPropsPath);
        string meshProps = File.ReadAllText(meshPropsPath);
        MatchCollection matRefs = Regex.Matches(meshProps, @"Material\s*=\s*\w+'([^.']+)\.([^']+)'");
        Assert.GreaterOrEqual(matRefs.Count, 13, "expected 13 material slots on SI_H01_Rf");
        string texturesRoot = Path.Combine(Application.dataPath, "Resources/Data/Textures");
        var pkgDirByLower = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string dir in Directory.GetDirectories(texturesRoot))
            pkgDirByLower[Path.GetFileName(dir)] = Path.GetFileName(dir);

        foreach (Match m in matRefs)
        {
            string pkg = m.Groups[1].Value;
            string stem = m.Groups[2].Value;
            Assert.IsTrue(pkgDirByLower.TryGetValue(pkg, out string actualPkg),
                "missing texture package folder for " + pkg + "." + stem);
            Material committed = Resources.Load<Material>("Data/Textures/" + actualPkg + "/Materials/" + stem);
            Assert.IsNotNull(committed, "missing committed material " + actualPkg + "/Materials/" + stem);
            Assert.AreEqual(1f, committed.GetFloat("_ZWrite"), 1e-5f,
                "SI_H01_Rf material " + pkg + "." + stem + " must have _ZWrite=1");
        }
    }

    [Test]
    public void Every_opaque_ob_normal_shader_in_the_corpus_writes_depth()
    {
        // Regression guard over every committed opaque OB_Normal Shader dump and every committed
        // RenderType: Opaque unblended .mat asset under Data/Textures (#2609).
        string root = Path.Combine(Application.dataPath, "Resources/Data/Textures");
        int checkedShaders = 0;
        bool previousIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            foreach (string file in Directory.EnumerateFiles(root, "*.props.txt", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                if (!Regex.IsMatch(text, @"^OutputBlending = OB_Normal", RegexOptions.Multiline)
                    || !Regex.IsMatch(text, @"^Opacity = None", RegexOptions.Multiline)
                    || !Regex.IsMatch(text, @"^AlphaTest = false", RegexOptions.Multiline)
                    || !Regex.IsMatch(text, @"^Diffuse = Texture'", RegexOptions.Multiline))
                    continue;
                string name = Path.GetFileName(file);
                name = name.Substring(0, name.Length - ".props.txt".Length);
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, Props(name, text));
                Assert.IsTrue(eval.ZWrite, name + " (" + file + "): opaque OB_Normal Shader must evaluate to ZWrite=true");
                checkedShaders++;
            }
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previousIgnore;
        }
        Assert.Greater(checkedShaders, 50, "expected the ~94 opaque OB_Normal shaders under " + root);

        int checkedOpaqueMats = 0;
        var brokenMats = new List<string>();
        foreach (string matFile in Directory.EnumerateFiles(root, "*.mat", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(matFile);
            if (!text.Contains("RenderType: Opaque")
                || !text.Contains("- _SrcBlend: 1")
                || !text.Contains("- _DstBlend: 0"))
                continue;
            checkedOpaqueMats++;
            if (Regex.IsMatch(text, @"^\s*- _ZWrite:\s*0\s*$", RegexOptions.Multiline))
                brokenMats.Add(matFile);
        }
        Assert.Greater(checkedOpaqueMats, 50, "expected opaque unblended .mat assets under " + root);
        Assert.IsEmpty(brokenMats,
            "Opaque unblended materials must not have _ZWrite: 0:\n" + string.Join("\n", brokenMats));
    }

    [Test]
    public void Godad_dragoncave_committed_combiner_shaders_resolve_texcoord_vertexcolor_chains()
    {
        const string pkg = "godad_dragoncave_t";
        Dictionary<string, string> props = LoadCommittedTexturePackageProps(pkg);
        foreach (string shader in new[]
                 {
                     "Godad_DC_bool_M", "Godad_DC_bridge_M", "Godad_DC_lavawall_m", "Godad_Dc_lavawall_2_m",
                     "Godad_DC_field_re_MM",
                 })
        {
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(pkg, shader, props);
            Assert.AreEqual(0, eval.Errors.Count, shader + ": " + string.Join("\n", eval.Errors));
            Assert.GreaterOrEqual(eval.CombineOp, 0, shader);
            Assert.IsTrue(eval.CombineMaskUsesVertexColor, shader);
            Assert.IsFalse(string.IsNullOrEmpty(eval.DiffuseTexture), shader);
            Assert.IsFalse(string.IsNullOrEmpty(eval.CombineTexture), shader);
        }
    }

    [Test]
    public void Godad_catacomb_GT_GODAD_FINAL_resolves_texcoord_vertexcolor_combiner()
    {
        const string pkg = "godad_catacomb_t";
        Dictionary<string, string> props = LoadCommittedTexturePackageProps(pkg);
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(pkg, "GT_GODAD_FINAL", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsTrue(eval.CombineMaskUsesVertexColor);
        Assert.AreEqual("godad_catacomb_t.GT_Godad_Cata_GOST001", eval.DiffuseTexture);
        Assert.AreEqual("godad_catacomb_t.GT_Godad_Cata_GOST002", eval.CombineTexture);
    }

    static Dictionary<string, string> LoadCommittedTexturePackageProps(string packageFolder)
    {
        string root = Path.Combine(Application.dataPath, "Resources/Data/Textures", packageFolder);
        Assume.That(Directory.Exists(root), "missing texture package " + packageFolder);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in Directory.GetFiles(root, "*.props.txt", SearchOption.AllDirectories))
        {
            string rel = path.Substring(root.Length + 1).Replace('\\', '/');
            string text = File.ReadAllText(path);
            string stem = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(path));
            map[stem] = text;
            map[packageFolder + "." + stem] = text;
            int slash = rel.IndexOf('/');
            if (slash > 0)
            {
                string group = rel.Substring(0, slash);
                int second = rel.IndexOf('/', slash + 1);
                if (second > 0)
                {
                    string mid = rel.Substring(slash + 1, second - slash - 1);
                    map[packageFolder + "." + mid + "." + stem] = text;
                }
            }
        }
        return map;
    }

    static Dictionary<string, string> Props(params string[] pairs)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i + 1 < pairs.Length; i += 2)
            map[pairs[i]] = pairs[i + 1];
        return map;
    }

    static void AssertCombinerApply(
        L2Ue2MaterialChain.Eval eval, float combineScale, float invertMask,
        Color? combineMaterial2Color = null, float hasCombine = 1f, string propsPackage = "FX_E_T")
    {
        Shader chain = Shader.Find(L2Ue2MaterialChain.ChainShaderName);
        Assert.IsNotNull(chain, L2Ue2MaterialChain.ChainShaderName + " missing");
        var material = new Material(chain);
        try
        {
            float time = combineMaterial2Color.HasValue ? 2f : 0f;
            L2Ue2MaterialApply.Apply(material, eval, time, _ => null, propsPackage);
            Assert.AreEqual(combineScale, material.GetFloat("_CombineModulateScale"), 1e-5f);
            Assert.AreEqual(invertMask, material.GetFloat("_CombineInvertMask"), 1e-5f);
            Assert.AreEqual(hasCombine, material.GetFloat("_HasCombine"), 1e-5f);
            Assert.AreEqual(eval.CombineOp, material.GetFloat("_CombineOp"), 1e-5f);
            if (combineMaterial2Color.HasValue)
            {
                Assert.AreEqual(1f, material.GetFloat("_HasCombineMaterial2Color"), 1e-5f);
                Color applied = material.GetColor("_CombineMaterial2Color");
                Color want = combineMaterial2Color.Value;
                Assert.AreEqual(want.r, applied.r, 1e-3f);
                Assert.AreEqual(want.g, applied.g, 1e-3f);
                Assert.AreEqual(want.b, applied.b, 1e-3f);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
