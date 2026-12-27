using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

/// <summary>
/// #2860 Ice Dagger (skill 1237) cast VFX. el_ice_dagger_v1237 was baked on Dec 9 and
/// never rebaked after the enum normalization (#2541) and the VertMesh VAT pipeline (#2845).
/// Cast = el_ice_dagger_ca (water00 VertMesh + Bubble sprites) + el_ice_dagger_pr
/// (MeshEmitter3 "Icedagger", StaticMesh watericedagger00).
/// Baked materials must equal what L2EffectGeneratorMaterialConfigurator produces from the .uc today.
/// </summary>
public sealed class IceDaggerVertMeshEditModeTests
{
    private const string Root = "Assets/Resources/Data/Effects/el_ice_dagger_v1237/";
    private const string CaPrefabPath = Root + "el_ice_dagger_ca/el_ice_dagger_ca.prefab";
    private const string CaWaterMatPath = Root + "el_ice_dagger_ca/VertMeshEmitter1.mat";
    private const string CaBubbleMatPath = Root + "el_ice_dagger_ca/SpriteEmitter2.mat";
    private const string PrIcicleMatPath = Root + "el_ice_dagger_pr/MeshEmitter3.mat";
    private const string PrPrefabPath = Root + "el_ice_dagger_pr/el_ice_dagger_pr.prefab";
    private const string HydroBubbleMatPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ca/SpriteEmitter6.mat";
    private const string ShaderRoot = "Assets/Resources/Data/Shaders/Skills/Common/";
    private const string PlacementPath = "Assets/StreamingAssets/Data/Meta/SkillVisual/skill-effect-placement.txt";

    private static readonly string[] IceDaggerClasses =
    {
        "el_ice_dagger_ca", "el_ice_dagger_pr", "el_ice_dagger_fl", "el_ice_dagger_ta",
    };

    [Test]
    public void Every_baked_ice_dagger_material_matches_current_generator_output()
    {
        var mismatches = new List<string>();
        int compared = 0;
        foreach (string cls in IceDaggerClasses)
        {
            string ucPath = Root + cls + ".uc";
            Assert.IsTrue(
                L2EffectUcEmitterParser.TryParseFileInfo(ucPath, out UcFileInfo info, out string err),
                ucPath + ": " + err);

            string dir = Path.Combine(Application.dataPath, "..", Root + cls);
            foreach (string matDisk in Directory.GetFiles(dir, "*.mat"))
            {
                string fileName = Path.GetFileNameWithoutExtension(matDisk);
                int meshSlot = 0;
                Match sub = Regex.Match(fileName, @"_sub(\d+)$");
                if (sub.Success)
                {
                    meshSlot = int.Parse(sub.Groups[1].Value, CultureInfo.InvariantCulture);
                    fileName = fileName.Substring(0, sub.Index);
                }

                UcEmitterDefinition emitter = info.Emitters.Find(e => e.EmitterName == fileName);
                Assert.IsNotNull(emitter, cls + ": no .uc emitter for material " + fileName);

                string matPath = Root + cls + "/" + Path.GetFileName(matDisk);
                Material baked = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                Assert.IsNotNull(baked, matPath);

                Material expected = Bake(info, emitter, meshSlot, FindSlotMesh(Root + cls + "/" + cls + ".prefab", baked));
                Assert.IsNotNull(expected, "Configure skipped for " + matPath);
                try
                {
                    compared++;
                    CompareMaterial(matPath, baked, expected, mismatches);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(expected);
                }
            }
        }

        Assert.GreaterOrEqual(compared, 17, "expected all ice dagger ca/pr/fl/ta materials");
        Assert.IsEmpty(
            mismatches,
            "Baked ice dagger materials differ from L2EffectGeneratorMaterialConfigurator output (stale bake):\n" +
            string.Join("\n", mismatches));
    }

    [Test]
    public void Ice_dagger_ca_water_vertmesh_uses_water00_vat_and_uc_size_keys()
    {
        GameObject caPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CaPrefabPath);
        Assert.IsNotNull(caPrefab);
        MeshFilter water = FindMeshFilter(caPrefab, "water");
        Assert.IsNotNull(water, "water MeshFilter not found in el_ice_dagger_ca");
        Assert.IsNotNull(water.sharedMesh);
        Assert.AreNotEqual("Quad", water.sharedMesh.name, "water must not fall back to Quad");
        Assert.AreEqual(103, water.sharedMesh.vertexCount, "water must use water00 103-wedge mesh");
        Assert.AreEqual(
            "0ef87a67e286f4d43b6093667c62c9b5",
            AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(water.sharedMesh)));

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(CaWaterMatPath);
        Assert.IsNotNull(mat);
        Assert.AreEqual(1f, mat.GetFloat("_VertMeshAnimEnable"), 1e-3f);
        Assert.AreEqual(31f, mat.GetFloat("_VertMeshFrameCount"), 1e-3f);
        Assert.AreEqual(30f, mat.GetFloat("_VertMeshSeqRate"), 1e-3f);
        Assert.AreEqual(1f, mat.GetFloat("_L2FxWorldCalibration"), 1e-3f);
        Assert.IsNotNull(mat.GetTexture("_VertMeshFramePosTex"), "water00 VAT must be bound");
        Assert.IsNotNull(mat.GetTexture("_MainTex"));
        Assert.AreEqual("fx_m_t0097", mat.GetTexture("_MainTex").name);
        Assert.AreEqual((float)BlendMode.SrcAlpha, mat.GetFloat("_SrcBlend"), 1e-3f);
        Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, mat.GetFloat("_DstBlend"), 1e-3f);
        Assert.AreEqual((float)CullMode.Off, mat.GetFloat("_Cull"), 1e-3f);
        Assert.AreEqual(1f, mat.GetFloat("_ColorFadeAlphaBlend"), 1e-3f);

        // .uc VertMeshEmitter1: SpinParticles, SpinsPerSecondRange X=-0.2, StartSpinRange X=0..1, 8 SizeScale keys.
        Assert.AreEqual(1f, mat.GetFloat("_SpinParticles"), 1e-3f);
        Assert.AreEqual(-0.2f, mat.GetVector("_SpsYawRangeUc").x, 1e-4f);
        Assert.AreEqual(0f, mat.GetVector("_StartSpinYawRangeUc").x, 1e-4f);
        Assert.AreEqual(1f, mat.GetVector("_StartSpinYawRangeUc").y, 1e-4f);
        Assert.AreEqual(8f, mat.GetFloat("_SizeKeyCount"), 1e-3f);
        Assert.AreEqual(0.5f, mat.GetVector("_SizeKey0").y, 1e-4f);
        Assert.AreEqual(1f, mat.GetVector("_SizeKey7").x, 1e-4f);
        Assert.AreEqual(0.5f, mat.GetVector("_SizeKey7").y, 1e-4f);
    }

    [Test]
    public void Ice_dagger_ca_bubbles_spawn_polar_like_hydro_blast()
    {
        Material bubble = AssetDatabase.LoadAssetAtPath<Material>(CaBubbleMatPath);
        Assert.IsNotNull(bubble);
        Assert.AreEqual(1f, bubble.GetFloat("_FullTlsShape"), 1e-3f, "StartLocationShape=2 (PTLS_Polar)");
        Assert.AreEqual(2f, bubble.GetFloat("_HeLocationShape"), 1e-3f);
        Assert.AreEqual(1f, bubble.GetFloat("_PtvdMode"), 1e-3f, "GetVelocityDirectionFrom=1");
        Assert.AreEqual(3f, bubble.GetFloat("_SizeScaleCount"), 1e-3f);
        Assert.AreEqual(17f, bubble.GetVector("_PolarRadiusRangeUc").x, 1e-4f);
        Assert.AreEqual(17f, bubble.GetVector("_PolarRadiusRangeUc").y, 1e-4f);

        Material hydro = AssetDatabase.LoadAssetAtPath<Material>(HydroBubbleMatPath);
        Assert.IsNotNull(hydro);
        Assert.AreEqual(1f, hydro.GetFloat("_FullTlsShape"), 1e-3f);
        Assert.AreEqual(2f, hydro.GetFloat("_HeLocationShape"), 1e-3f);
    }

    [Test]
    public void Shader_full_tls_shape_one_selects_polar_spawn_even_though_uc_ptls_polar_is_two()
    {
        string spritePass = File.ReadAllText(Path.Combine(
            Application.dataPath, "..", ShaderRoot + "SpriteEmitter/L2FxUnifiedSpriteEmitter.Pass.hlsl"));
        int fn = spritePass.IndexOf("void L2FxUnifiedSprite_ResolveFullTls(", StringComparison.Ordinal);
        Assert.Greater(fn, -1);
        string body = spritePass.Substring(fn);
        int boxBranch = body.IndexOf("if (_FullTlsShape < 0.5)", StringComparison.Ordinal);
        int polar = body.IndexOf("L2Fx_SpritePolar_GetRandUe(", StringComparison.Ordinal);
        Assert.Greater(boxBranch, -1, "box/range path is taken when _FullTlsShape < 0.5");
        Assert.Greater(polar, boxBranch, "polar path (L2Fx_SpritePolar_GetRandUe) is the _FullTlsShape >= 0.5 branch");

        string polarLib = File.ReadAllText(Path.Combine(
            Application.dataPath, "..", ShaderRoot + "Decompile_Common/L2FxSpritePolar.hlsl"));
        StringAssert.Contains("StartLocationShape == PTLS_Polar", polarLib);

        string configurator = File.ReadAllText(Path.Combine(
            Application.dataPath, "..", "Assets/Editor/L2EffectGenerator/Materials/L2EffectGeneratorMaterialConfigurator.cs"));
        Assert.IsTrue(
            Regex.IsMatch(configurator, @"_FullTlsShape""\s*,\s*\w+\.IsPolarShape\s*\?\s*1"),
            "Configurator writes _FullTlsShape = IsPolarShape ? 1 : 0");
    }

    [Test]
    public void Icicle_is_pr_MeshEmitter3_watericedagger00_and_rotates_via_actor_RotPerSecond()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(Root + "el_ice_dagger_pr.uc", out UcFileInfo pr, out string err),
            err);
        UcEmitterDefinition icicle = pr.Emitters.Find(e => e.EmitterName == "MeshEmitter3");
        Assert.IsNotNull(icicle);
        Assert.AreEqual("Icedagger", icicle.ParticleSlotName);
        StringAssert.Contains("watericedagger00", icicle.StaticMeshReference);
        Assert.IsTrue(icicle.SpinParticles);
        Assert.AreEqual(0.01f, icicle.SpinsPerSecondRange.Z.Min, 1e-5f, "particle spin is only 0.01 rev/s on roll");
        Assert.AreEqual(12, icicle.SizeScaleKeys.Count, "icicle grows 0.05 -> 1.35 over 12 SizeScale keys");

        GameObject prPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrPrefabPath);
        MeshFilter icicleFilter = FindMeshFilter(prPrefab, "Icedagger");
        Assert.IsNotNull(icicleFilter);
        Assert.AreNotEqual("Quad", icicleFilter.sharedMesh.name);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(PrIcicleMatPath);
        Assert.AreEqual(8f, mat.GetFloat("_SizeKeyCount"), 1e-3f, "icicle SizeScale must not be collapsed (shader stores up to 8 keys)");

        // Visible rotation comes from the actor: skill-effect-placement row 1237 casting el_ice_dagger_pr.
        Dictionary<string, string> row = ReadPlacementRow("el_ice_dagger_pr", "casting");
        Assert.AreEqual("1", row["b_rot_emitter"]);
        Assert.AreEqual(30000f, float.Parse(row["rot_per_second_roll"], CultureInfo.InvariantCulture), 1e-3f);

        Dictionary<string, string> caRow = ReadPlacementRow("el_ice_dagger_ca", "casting");
        Assert.AreEqual("1", caRow["b_rot_emitter"]);
        Assert.AreEqual(-30000f, float.Parse(caRow["rot_per_second_yaw"], CultureInfo.InvariantCulture), 1e-3f);
    }

    [Test]
    public void Earlier_brighten_and_ptdu_up_fixes_survive_in_ice_dagger_folder()
    {
        Material brighten = AssetDatabase.LoadAssetAtPath<Material>(Root + "at_sonic_rage_ta/SpriteEmitter0.mat");
        Assert.IsNotNull(brighten);
        Assert.AreEqual((float)BlendMode.OneMinusSrcColor, brighten.GetFloat("_DstBlend"), 1e-3f, "PTDS_Brighten _DstBlend 6");
        Material brighten2 = AssetDatabase.LoadAssetAtPath<Material>(Root + "at_sonic_rage_ta/SpriteEmitter6.mat");
        Assert.AreEqual(1f, brighten2.GetFloat("_OrientationMode"), 1e-3f);

        Material needle = AssetDatabase.LoadAssetAtPath<Material>(Root + "el_ice_dagger_ta/SpriteEmitter9.mat");
        Assert.IsNotNull(needle);
        Assert.AreEqual(1f, needle.GetFloat("_OrientationMode"), 1e-3f, "PTDU_Up _OrientationMode 1");
    }

    // Same inputs as L2EffectGeneratorPrefabBuilder: the emitter slot mesh decides
    // multi-section handling (separate _sub materials vs _SecondTex).
    private static Mesh FindSlotMesh(string prefabPath, Material baked)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            return null;
        foreach (MeshRenderer mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
        {
            foreach (Material m in mr.sharedMaterials)
            {
                if (m != baked)
                    continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                return mf != null ? mf.sharedMesh : null;
            }
        }
        return null;
    }

    private static Material Bake(UcFileInfo info, UcEmitterDefinition emitter, int meshSlotIndex, Mesh slotMesh)
    {
        Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(emitter.ClassName);
        if (shader == null)
            return null;
        var mat = new Material(shader);
        bool prev = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            List<Texture2D> textures = L2EffectGeneratorMaterialConfigurator.ResolveTextures(emitter, slotMesh);
            Texture2D slotTexture = textures.Count > 0
                ? textures[Math.Min(meshSlotIndex, textures.Count - 1)]
                : null;
            L2EffectGeneratorMaterialConfigurator.Configure(
                mat,
                emitter,
                slotMesh,
                slotTexture,
                effectClassName: info.ClassName,
                extendsClass: info.ExtendsClass,
                meshSlotIndex: meshSlotIndex);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prev;
        }
        return mat;
    }

    private static void CompareMaterial(string path, Material baked, Material expected, List<string> mismatches)
    {
        if (baked.shader != expected.shader)
        {
            mismatches.Add(path + ": shader " + baked.shader.name + " != " + expected.shader.name);
            return;
        }

        Shader shader = baked.shader;
        int count = shader.GetPropertyCount();
        for (int i = 0; i < count; i++)
        {
            string name = shader.GetPropertyName(i);
            switch (shader.GetPropertyType(i))
            {
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    float fb = baked.GetFloat(name);
                    float fe = expected.GetFloat(name);
                    if (Mathf.Abs(fb - fe) > 1e-4f)
                        mismatches.Add(path + ": " + name + " baked=" + fb + " generator=" + fe);
                    break;
                case ShaderPropertyType.Color:
                case ShaderPropertyType.Vector:
                    Vector4 vb = baked.GetVector(name);
                    Vector4 ve = expected.GetVector(name);
                    if ((vb - ve).sqrMagnitude > 1e-8f)
                        mismatches.Add(path + ": " + name + " baked=" + vb.ToString("F4") + " generator=" + ve.ToString("F4"));
                    break;
                case ShaderPropertyType.Texture:
                    Texture tb = baked.GetTexture(name);
                    Texture te = expected.GetTexture(name);
                    if (tb != te)
                        mismatches.Add(path + ": " + name + " baked=" + (tb ? tb.name : "null") + " generator=" + (te ? te.name : "null"));
                    break;
            }
        }

        foreach (string keyword in expected.shaderKeywords)
        {
            if (!baked.IsKeywordEnabled(keyword))
                mismatches.Add(path + ": keyword " + keyword + " missing on baked material");
        }
    }

    private static Dictionary<string, string> ReadPlacementRow(string effectClass, string phase)
    {
        string[] lines = File.ReadAllLines(Path.Combine(Application.dataPath, "..", PlacementPath));
        string[] header = lines[0].Split('\t');
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split('\t');
            var row = new Dictionary<string, string>();
            for (int c = 0; c < header.Length && c < cols.Length; c++)
                row[header[c]] = cols[c];
            if (row.TryGetValue("skill_id", out string id) && id == "1237" &&
                row.TryGetValue("effect_class", out string ec) && ec == effectClass &&
                row.TryGetValue("phase", out string ph) && ph == phase)
                return row;
        }
        Assert.Fail("placement row not found: " + effectClass + " " + phase);
        return null;
    }

    private static MeshFilter FindMeshFilter(GameObject root, string namePart)
    {
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.gameObject.name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                return mf;
        }
        return null;
    }
}

