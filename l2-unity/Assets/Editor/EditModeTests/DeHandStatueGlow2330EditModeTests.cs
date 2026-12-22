using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2330 / #2506 Dark Elven Village (20_18): the central hand statue O_DE_Center_obj (StaticMeshActor402,
/// 11374,16847,-4832) glows in retail through four official Emitter actors placed on it:
/// Emitter1 (we_2dcd618531824d3f, MeshEmitter StaticMesh'Oren_DEV_S.DE_effect', PTDS_Brighten),
/// Emitter8 (we_45a2ccfc573b99a2), Emitter3 (we_24fbeabccd8d89fa, stars) and Emitter6 (we_e2680daa7c2684ca).
/// </summary>
public sealed class DeHandStatueGlow2330EditModeTests
{
    const string World = "Assets/Resources/Data/Effects/world/";
    const string DeEffectMesh = "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/DE_effect.asset";

    static readonly Vector3 Statue = new Vector3(11374.0703f, 16846.7109f, -4832.1582f);

    static readonly Dictionary<string, string> StatueEmitters = new Dictionary<string, string>
    {
        { "Emitter1", "we_2dcd618531824d3f" },
        { "Emitter8", "we_45a2ccfc573b99a2" },
        { "Emitter3", "we_24fbeabccd8d89fa" },
        { "Emitter6", "we_e2680daa7c2684ca" },
    };

    [Test]
    public void Statue_emitters_are_placed_on_the_hand_and_have_generated_prefabs()
    {
        OfficialWorldEmitterTable.ClearForTests();
        OfficialWorldEmitterTable.Load();
        var rows = OfficialWorldEmitterTable.ForMap("20_18");
        Assert.IsNotNull(rows, "official-world-emitters table has no 20_18 rows");

        var seen = new HashSet<string>();
        foreach (OfficialWorldEmitterTable.Emitter row in rows)
        {
            string expected;
            if (!StatueEmitters.TryGetValue(row.name, out expected))
                continue;
            seen.Add(row.name);
            Assert.AreEqual(expected, row.prefabClass, "20_18 " + row.name + " prefab class");
            Vector3 l = new Vector3(row.location.x, row.location.y, row.location.z);
            Assert.Less(Vector2.Distance(new Vector2(l.x, l.y), new Vector2(Statue.x, Statue.y)), 60f,
                "20_18 " + row.name + " is not on the central hand statue");

            string prefabPath = World + expected + "/" + expected + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, "20_18 " + row.name + " (" + expected + ") world emitter prefab missing at " + prefabPath);
            Assert.IsNotNull(Resources.Load<GameObject>(row.ResourcesPath),
                "20_18 " + row.name + " prefab not loadable through Resources path " + row.ResourcesPath);
        }

        Assert.AreEqual(StatueEmitters.Count, seen.Count, "not all four statue emitters are in the official table");
    }

    [Test]
    public void Emitter1_renders_the_original_DE_effect_mesh_with_brighten_blend()
    {
        Mesh deEffect = AssetDatabase.LoadAssetAtPath<Mesh>(DeEffectMesh);
        Assert.IsNotNull(deEffect, "Oren_DEV_S.DE_effect mesh missing at " + DeEffectMesh);
        Assert.AreEqual(2, deEffect.subMeshCount, "DE_effect has 2 material slots in Oren_DEV_S (fx_m_t0050, fx_m_t0042)");

        string prefabPath = World + "we_2dcd618531824d3f/we_2dcd618531824d3f.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "Emitter1 prefab missing at " + prefabPath);

        bool found = false;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != deEffect)
                continue;
            found = true;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            Assert.IsNotNull(mr, "DE_effect MeshFilter without MeshRenderer");
            Assert.AreEqual(2, mr.sharedMaterials.Length, "DE_effect renderer material slots");
            foreach (Material m in mr.sharedMaterials)
            {
                Assert.IsNotNull(m, "DE_effect renderer has an empty material slot");
                // PTDS_Brighten: Src=One (1), Dest=OneMinusSrcColor (6 == D3DBLEND_INVSRCCOLOR),
                // NOT OneMinusSrcAlpha (10), which produces black opaque rectangles on opaque-alpha textures.
                Assert.AreEqual((float)BlendMode.One, m.GetFloat("_SrcBlend"), m.name + " _SrcBlend");
                Assert.AreEqual((float)BlendMode.OneMinusSrcColor, m.GetFloat("_DstBlend"), m.name + " _DstBlend");
                Assert.IsNotNull(m.mainTexture ?? (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null),
                    m.name + " has no texture (original DE_effect skins fx_m_t0050 / fx_m_t0042)");
            }
        }
        Assert.IsTrue(found, "Emitter1 prefab does not use the DE_effect mesh");
    }

    [Test]
    public void Ptds_brighten_configures_one_minus_src_color_not_one_minus_src_alpha()
    {
        Shader meshShader = L2EffectGeneratorMaterialConfigurator.ResolveShader("MeshEmitter");
        Assert.IsNotNull(meshShader, "MeshEmitter unified shader missing");

        var mat = new Material(meshShader);
        try
        {
            var emitter = new UcEmitterDefinition
            {
                ClassName = "MeshEmitter",
                EmitterName = "TestBrightenMesh",
                DrawStyle = "PTDS_Brighten",
                UseMeshBlendMode = false,
                HasUseMeshBlendMode = true,
                RenderTwoSided = true,
                TextureReference = "Texture'LineageEffectsTextures.fx_m_t0042'",
            };
            L2EffectGeneratorMaterialConfigurator.Configure(mat, emitter, null);
            Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_SrcBlend"), "PTDS_Brighten _SrcBlend");
            Assert.AreEqual((float)BlendMode.OneMinusSrcColor, mat.GetFloat("_DstBlend"),
                "PTDS_Brighten _DstBlend must be BlendMode.OneMinusSrcColor (6), not OneMinusSrcAlpha (10)");
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Emitter8_omitted_lifetime_uses_ue2_default_4s_not_1s()
    {
        var omitted = new UcEmitterDefinition
        {
            ClassName = "SpriteEmitter",
            EmitterName = "SpriteEmitter0",
            FadeIn = true,
            FadeInEndTime = 0.40f,
            FadeOut = true,
            FadeOutStartTime = 0.80f,
            HasLifetimeRange = false,
        };
        omitted.ResolveLifetimeRange(out float min, out float max);
        Assert.AreEqual(4f, min, 1e-4f, "UE2 ParticleEmitter default LifetimeRange.Min is 4s");
        Assert.AreEqual(4f, max, 1e-4f, "UE2 ParticleEmitter default LifetimeRange.Max is 4s");

        Material sprite0 = AssetDatabase.LoadAssetAtPath<Material>(World + "we_45a2ccfc573b99a2/SpriteEmitter_0.mat");
        Assert.IsNotNull(sprite0, "Emitter8 SpriteEmitter_0.mat missing");
        Vector4 life0 = sprite0.GetVector("_LifetimeRange");
        Assert.AreEqual(4f, life0.x, 1e-3f, "Emitter8 SpriteEmitter_0 _LifetimeRange.x");
        Assert.AreEqual(4f, life0.y, 1e-3f, "Emitter8 SpriteEmitter_0 _LifetimeRange.y");

        Material mesh1 = AssetDatabase.LoadAssetAtPath<Material>(World + "we_45a2ccfc573b99a2/MeshEmitter_1.mat");
        Assert.IsNotNull(mesh1, "Emitter8 MeshEmitter_1.mat missing");
        Vector4 life1 = mesh1.GetVector("_LifetimeRange");
        Assert.AreEqual(4f, life1.x, 1e-3f, "Emitter8 MeshEmitter_1 _LifetimeRange.x");
        Assert.AreEqual(4f, life1.y, 1e-3f, "Emitter8 MeshEmitter_1 _LifetimeRange.y");
    }

    [Test]
    public void World_ptds_brighten_materials_use_one_minus_src_color()
    {
        string worldDir = Path.Combine(Application.dataPath, "Resources/Data/Effects/world");
        Assert.IsTrue(Directory.Exists(worldDir), "world emitter folder missing: " + worldDir);

        var blockRx = new Regex(@"Begin Object Class=(\w+) Name=(\w+)(.*?)End Object", RegexOptions.Singleline);
        var brightenRx = new Regex(@"DrawStyle\s*=\s*PTDS_Brighten\b", RegexOptions.IgnoreCase);
        var bad = new List<string>();

        foreach (string ucPath in Directory.GetFiles(worldDir, "we_*.uc", SearchOption.AllDirectories))
        {
            string dir = Path.GetDirectoryName(ucPath);
            string ucText = File.ReadAllText(ucPath);
            var brightenNames = new HashSet<string>();
            foreach (Match m in blockRx.Matches(ucText))
            {
                if (brightenRx.IsMatch(m.Groups[3].Value))
                    brightenNames.Add(m.Groups[2].Value);
            }
            if (brightenNames.Count == 0)
                continue;

            foreach (string matPath in Directory.GetFiles(dir, "*.mat"))
            {
                string stem = Path.GetFileNameWithoutExtension(matPath);
                string baseName = Regex.Replace(stem, @"_sub\d+$", "");
                if (!brightenNames.Contains(baseName))
                    continue;
                string assetPath = "Assets" + matPath.Substring(Application.dataPath.Length).Replace('\\', '/');
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (mat == null)
                    continue;
                float src = mat.GetFloat("_SrcBlend");
                float dst = mat.GetFloat("_DstBlend");
                if (Mathf.Abs(src - (float)BlendMode.One) > 0.1f ||
                    Mathf.Abs(dst - (float)BlendMode.OneMinusSrcColor) > 0.1f)
                {
                    bad.Add(assetPath + $" (Src={src}, Dst={dst})");
                }
            }
        }

        Assert.IsEmpty(bad, "PTDS_Brighten world emitter materials with wrong blend mode:\n" + string.Join("\n", bad));
    }

    [Test]
    public void Unified_sprite_random_subdivision_is_end_exclusive_and_mesh_spin_preserves_pitch_sign()
    {
        string spritePass = File.ReadAllText(Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/Skills/Common/SpriteEmitter/L2FxUnifiedSpriteEmitter.Pass.hlsl"));
        StringAssert.Contains("L2Fx_FlipbookSubDivisionRandomFrameExclusive(", spritePass,
            "UseRandomSubdivision must use exclusive SubdivisionEnd [Start, End) per L2FxHE_AtlasSubdivision.hlsl");

        string meshSpin = File.ReadAllText(Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/Skills/Common/Decompile_Common/L2FxMeshSpin.hlsl"));
        StringAssert.DoesNotContain("-pitchYawRollRadians", meshSpin,
            "L2Fx_MeshSpin_RotateUnityLocalPositionPitchYawRoll must not negate pitchYawRollRadians (flips DE_effect upside down)");
    }
}
