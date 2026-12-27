using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2932 PR B: PTDU_Up (UseDirectionAs=1) unified SpriteEmitter materials must match
/// <see cref="L2EffectGeneratorMaterialConfigurator"/> render state, especially _OrientationMode.
/// </summary>
public sealed class PtduUp2932EditModeTests
{
    const int Pr2932PatchedMaterialCount = 130;

    const string WarCrySprite =
        "Assets/Resources/Data/Effects/mo_war_cry_v78/mo_war_cry_ca/SpriteEmitter24.mat";
    const string WarCryUc =
        "Assets/Resources/Data/Effects/mo_war_cry_v78/mo_war_cry_ca.uc";
    const string EyeOfHunterCastSprite =
        "Assets/Resources/Data/Effects/mo_dash_v4/mo_dash_ca/SpriteEmitter48.mat";
    const string EyeOfHunterCastUc =
        "Assets/Resources/Data/Effects/mo_dash_v4/mo_dash_ca.uc";
    const string EyeOfHunterTaSprite =
        "Assets/Resources/Data/Effects/mo_dash_v4/mo_dash_ta/SpriteEmitter8.mat";
    const string EyeOfHunterTaUc =
        "Assets/Resources/Data/Effects/mo_dash_v4/mo_dash_ta.uc";

    static readonly Regex SubMatSuffixRx = new Regex(@"_sub(?<slot>\d+)$", RegexOptions.Compiled);

    [TestCase("0", "PTDU_None", 0f)]
    [TestCase("1", "PTDU_Up", 1f)]
    [TestCase("4", "PTDU_Normal", 2f)]
    [TestCase("3", "PTDU_Forward", 3f)]
    [TestCase("PTDU_Up", "PTDU_Up", 1f)]
    public void NormalizeUseDirectionAs_maps_interlude_numeric_ordinals(
        string raw,
        string expectedName,
        float expectedOrientationMode)
    {
        Assert.AreEqual(expectedName, L2EffectUcEmitterParser.NormalizeUseDirectionAs(raw));

        var emitter = new UcEmitterDefinition
        {
            ClassName = "SpriteEmitter",
            EmitterName = "DirProbe",
            UseDirectionAs = L2EffectUcEmitterParser.NormalizeUseDirectionAs(raw),
        };

        Material mat = BakeConfiguratorMaterial(
            new UcFileInfo { ClassName = "dir_probe" },
            emitter,
            0);
        Assert.IsNotNull(mat);
        try
        {
            Assert.AreEqual(
                expectedOrientationMode,
                mat.GetFloat("_OrientationMode"),
                1e-4f,
                "_OrientationMode for " + raw);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void War_cry_cast_sprite_uc_parses_PTDU_Up_on_SpriteEmitter24()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(WarCryUc, out UcFileInfo info, out _),
            WarCryUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter24");
        Assert.IsNotNull(em, "SpriteEmitter24");
        Assert.AreEqual("PTDU_Up", em.UseDirectionAs);
    }

    [Test]
    public void Eye_of_hunter_dash_ca_uc_parses_PTDU_Up_on_SpriteEmitter48()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(EyeOfHunterCastUc, out UcFileInfo info, out _),
            EyeOfHunterCastUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter48");
        Assert.IsNotNull(em, "SpriteEmitter48");
        Assert.AreEqual("PTDU_Up", em.UseDirectionAs);
    }

    [Test]
    public void Eye_of_hunter_dash_ta_uc_parses_PTDU_Up_on_SpriteEmitter8()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(EyeOfHunterTaUc, out UcFileInfo info, out _),
            EyeOfHunterTaUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter8");
        Assert.IsNotNull(em, "SpriteEmitter8");
        Assert.AreEqual("PTDU_Up", em.UseDirectionAs);
    }

    [Test]
    public void War_cry_and_eye_of_hunter_materials_use_PTDU_Up_orientation_mode()
    {
        Material warCry = AssetDatabase.LoadAssetAtPath<Material>(WarCrySprite);
        Material eyeCast = AssetDatabase.LoadAssetAtPath<Material>(EyeOfHunterCastSprite);
        Material eyeTa = AssetDatabase.LoadAssetAtPath<Material>(EyeOfHunterTaSprite);
        Assert.IsNotNull(warCry, WarCrySprite);
        Assert.IsNotNull(eyeCast, EyeOfHunterCastSprite);
        Assert.IsNotNull(eyeTa, EyeOfHunterTaSprite);
        Assert.AreEqual(1f, warCry.GetFloat("_OrientationMode"), 1e-4f, WarCrySprite);
        Assert.AreEqual(1f, eyeCast.GetFloat("_OrientationMode"), 1e-4f, EyeOfHunterCastSprite);
        Assert.AreEqual(1f, eyeTa.GetFloat("_OrientationMode"), 1e-4f, EyeOfHunterTaSprite);
    }

    [Test]
    public void Pr2932_patched_materials_render_state_matches_material_configurator()
    {
        List<string> manifest = LoadPr2932MatAssetPaths();
        Assert.AreEqual(Pr2932PatchedMaterialCount, manifest.Count, "pr2932_ptdu_up_mat_paths.txt entry count");

        var mismatches = new List<string>();
        foreach (string assetPath in manifest)
        {
            if (!TryGetPtduUpSpriteEmitterForMat(
                    assetPath,
                    out UcFileInfo info,
                    out UcEmitterDefinition emitter,
                    out int meshSlot))
            {
                mismatches.Add(assetPath + " (could not resolve PTDU_Up UC SpriteEmitter)");
                continue;
            }

            Material committed = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (committed == null || committed.shader == null ||
                !IsUnifiedSpriteShader(committed.shader.name))
            {
                mismatches.Add(assetPath + " (missing or non-unified sprite material)");
                continue;
            }

            Material expected = BakeConfiguratorMaterial(info, emitter, meshSlot);
            if (expected == null)
            {
                mismatches.Add(assetPath + " (Configure skipped)");
                continue;
            }

            try
            {
                CompareRenderState(assetPath, committed, expected, emitter, mismatches);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        Assert.IsEmpty(
            mismatches,
            "PR B patched materials must match L2EffectGeneratorMaterialConfigurator render state:\n" +
            string.Join("\n", mismatches));
    }

    [Test]
    public void Unified_sprite_emitter_audit_allows_forward_orientation_mode()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(WarCrySprite);
        Assert.IsNotNull(mat);
        mat = new Material(mat);
        mat.SetFloat("_OrientationMode", 3f);
        try
        {
            Assert.IsTrue(L2FxUnifiedSpriteEmitterAudit.AuditMaterial(mat, WarCrySprite));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    static List<string> LoadPr2932MatAssetPaths()
    {
        var paths = new List<string>();
        string listPath = Path.Combine(
            Application.dataPath,
            "Editor/EditModeTests/pr2932_ptdu_up_mat_paths.txt");
        Assert.IsTrue(File.Exists(listPath), "missing manifest " + listPath);
        foreach (string line in File.ReadAllLines(listPath))
        {
            string trimmed = line.Trim();
            if (trimmed.Length > 0 && !trimmed.StartsWith("#", StringComparison.Ordinal))
            {
                paths.Add(trimmed);
            }
        }

        return paths;
    }

    static bool TryGetPtduUpSpriteEmitterForMat(
        string matAssetPath,
        out UcFileInfo info,
        out UcEmitterDefinition emitter,
        out int meshSlotIndex)
    {
        info = null;
        emitter = null;
        meshSlotIndex = 0;

        string matDisk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", matAssetPath));
        string matDir = Path.GetDirectoryName(matDisk);
        string fileName = Path.GetFileNameWithoutExtension(matDisk);
        Match sub = SubMatSuffixRx.Match(fileName);
        if (sub.Success)
        {
            meshSlotIndex = int.Parse(sub.Groups["slot"].Value);
            fileName = fileName.Substring(0, sub.Index);
        }

        string ucPath = ResolveUcPathForMatDir(matDir);
        if (ucPath == null)
        {
            return false;
        }

        info = L2EffectUcEmitterParser.ParseFileText(File.ReadAllText(ucPath));
        emitter = info.Emitters.Find(e => e.EmitterName == fileName);
        return emitter != null &&
               string.Equals(emitter.ClassName, "SpriteEmitter", StringComparison.OrdinalIgnoreCase) &&
               string.Equals(
                   L2EffectUcEmitterParser.NormalizeUseDirectionAs(emitter.UseDirectionAs),
                   "PTDU_Up",
                   StringComparison.OrdinalIgnoreCase);
    }

    static Material BakeConfiguratorMaterial(UcFileInfo info, UcEmitterDefinition emitter, int meshSlotIndex)
    {
        Shader shader = L2EffectGeneratorMaterialConfigurator.ResolveShader(emitter.ClassName);
        if (shader == null)
        {
            return null;
        }

        var mat = new Material(shader);
        bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            L2EffectGeneratorMaterialConfigurator.Configure(
                mat,
                emitter,
                null,
                Texture2D.whiteTexture,
                effectClassName: info.ClassName,
                extendsClass: info.ExtendsClass,
                meshSlotIndex: meshSlotIndex);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prevIgnoreLogs;
        }

        return mat;
    }

    static void CompareRenderState(
        string assetPath,
        Material committed,
        Material expected,
        UcEmitterDefinition emitter,
        List<string> mismatches)
    {
        CompareFloat(assetPath, committed, expected, "_OrientationMode", emitter, mismatches);
        CompareFloat(assetPath, committed, expected, "_SrcBlend", emitter, mismatches);
        CompareFloat(assetPath, committed, expected, "_DstBlend", emitter, mismatches);
        CompareFloat(assetPath, committed, expected, "_ZWrite", emitter, mismatches);
        CompareFloat(assetPath, committed, expected, "_Cull", emitter, mismatches);
    }

    static void CompareFloat(
        string assetPath,
        Material committed,
        Material expected,
        string property,
        UcEmitterDefinition emitter,
        List<string> mismatches)
    {
        if (!committed.HasProperty(property) || !expected.HasProperty(property))
        {
            return;
        }

        float got = committed.GetFloat(property);
        float exp = expected.GetFloat(property);
        if (Mathf.Abs(got - exp) > 1e-4f)
        {
            mismatches.Add(
                assetPath +
                $" UC SpriteEmitter/{emitter.EmitterName} UseDirectionAs={emitter.UseDirectionAs}" +
                $" committed {property}={got} Configure {property}={exp}");
        }
    }

    static bool IsUnifiedSpriteShader(string shaderName)
    {
        return shaderName == L2EffectGeneratorMaterialConfigurator.SpriteShaderName;
    }

    static string ResolveUcPathForMatDir(string matDir)
    {
        string folderName = Path.GetFileName(matDir);
        string[] local = Directory.GetFiles(matDir, "*.uc");
        if (local.Length > 0)
        {
            return local[0];
        }

        string nested = Path.Combine(matDir, folderName + ".uc");
        if (File.Exists(nested))
        {
            return nested;
        }

        string parent = Directory.GetParent(matDir)?.FullName;
        if (parent != null)
        {
            string parentUc = Path.Combine(parent, folderName + ".uc");
            if (File.Exists(parentUc))
            {
                return parentUc;
            }
        }

        return null;
    }
}