using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #2932 PR C: GetVelocityDirectionFrom (PTVD) unified emitter materials must match
/// <see cref="L2EffectGeneratorMaterialConfigurator"/> (_PtvdMode).
/// </summary>
public sealed class Ptvd2932EditModeTests
{
    const int Pr2932PatchedMaterialCount = 220;

    const string LionheartTaSprite =
        "Assets/Resources/Data/Effects/mo_battle_roar_v346/mo_battle_roar_ta/SpriteEmitter3.mat";
    const string LionheartTaUc =
        "Assets/Resources/Data/Effects/mo_battle_roar_v346/mo_battle_roar_ta.uc";
    const string BraveheartTaSprite =
        "Assets/Resources/Data/Effects/wh_heal_v1012/wh_cure_poison_ta/SpriteEmitter8.mat";
    const string BraveheartTaUc =
        "Assets/Resources/Data/Effects/wh_heal_v1012/wh_cure_poison_ta.uc";

    static readonly Regex SubMatSuffixRx = new Regex(@"_sub(?<slot>\d+)$", RegexOptions.Compiled);

    [TestCase("0", "PTVD_None", 0f)]
    [TestCase("1", "PTVD_StartPositionAndOwner", 1f)]
    [TestCase("2", "PTVD_OwnerAndStartPosition", 2f)]
    [TestCase("3", "PTVD_AddRadial", "PTVD_AddRadial")]
    [TestCase("PTVD_OwnerAndStartPosition", "PTVD_OwnerAndStartPosition", 2f)]
    public void NormalizeGetVelocityDirectionFrom_maps_interlude_numeric_ordinals(
        string raw,
        string expectedName,
        object expectedPtvdModeOrName)
    {
        Assert.AreEqual(expectedName, L2EffectUcEmitterParser.NormalizeGetVelocityDirectionFrom(raw));

        if (expectedPtvdModeOrName is string)
        {
            return;
        }

        float expectedMode = (float)expectedPtvdModeOrName;
        var emitter = new UcEmitterDefinition
        {
            ClassName = "SpriteEmitter",
            EmitterName = "PtvdProbe",
            GetVelocityDirectionFrom =
                L2EffectUcEmitterParser.NormalizeGetVelocityDirectionFrom(raw),
        };

        Material mat = BakeConfiguratorMaterial(
            new UcFileInfo { ClassName = "ptvd_probe" },
            emitter,
            0);
        Assert.IsNotNull(mat);
        try
        {
            Assert.AreEqual(expectedMode, mat.GetFloat("_PtvdMode"), 1e-4f, "_PtvdMode for " + raw);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Lionheart_battle_roar_ta_uc_parses_PTVD_OwnerAndStartPosition_on_SpriteEmitter3()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(LionheartTaUc, out UcFileInfo info, out _),
            LionheartTaUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter3");
        Assert.IsNotNull(em, "SpriteEmitter3");
        Assert.AreEqual("PTVD_OwnerAndStartPosition", em.GetVelocityDirectionFrom);
    }

    [Test]
    public void Braveheart_cure_poison_ta_uc_parses_PTVD_on_SpriteEmitter8()
    {
        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFileInfo(BraveheartTaUc, out UcFileInfo info, out _),
            BraveheartTaUc);
        UcEmitterDefinition em = info.Emitters.Find(e => e.EmitterName == "SpriteEmitter8");
        Assert.IsNotNull(em, "SpriteEmitter8");
        Assert.AreEqual("PTVD_OwnerAndStartPosition", em.GetVelocityDirectionFrom);
    }

    [Test]
    public void Lionheart_and_braveheart_ta_materials_use_authored_PTVD_mode()
    {
        Material lion = AssetDatabase.LoadAssetAtPath<Material>(LionheartTaSprite);
        Material brave = AssetDatabase.LoadAssetAtPath<Material>(BraveheartTaSprite);
        Assert.IsNotNull(lion, LionheartTaSprite);
        Assert.IsNotNull(brave, BraveheartTaSprite);
        Assert.AreEqual(2f, lion.GetFloat("_PtvdMode"), 1e-4f, LionheartTaSprite);
        Assert.AreEqual(2f, brave.GetFloat("_PtvdMode"), 1e-4f, BraveheartTaSprite);
    }

    [Test]
    public void Pr2932_patched_materials_ptvd_mode_matches_material_configurator()
    {
        List<string> manifest = LoadPr2932MatAssetPaths();
        Assert.AreEqual(Pr2932PatchedMaterialCount, manifest.Count, "pr2932_ptvd_mat_paths.txt entry count");

        var mismatches = new List<string>();
        foreach (string assetPath in manifest)
        {
            if (!TryGetPtvdEmitterForMat(assetPath, out UcFileInfo info, out UcEmitterDefinition emitter, out int meshSlot))
            {
                mismatches.Add(assetPath + " (could not resolve UC emitter with PTVD)");
                continue;
            }

            Material committed = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (committed == null || committed.shader == null)
            {
                mismatches.Add(assetPath + " (missing material)");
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
                ComparePtvdMode(assetPath, committed, expected, emitter, mismatches);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        Assert.IsEmpty(
            mismatches,
            "PR C patched materials must match L2EffectGeneratorMaterialConfigurator _PtvdMode:\n" +
            string.Join("\n", mismatches));
    }

    static List<string> LoadPr2932MatAssetPaths()
    {
        var paths = new List<string>();
        string listPath = Path.Combine(
            Application.dataPath,
            "Editor/EditModeTests/pr2932_ptvd_mat_paths.txt");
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

    static bool TryGetPtvdEmitterForMat(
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
        if (emitter == null)
        {
            return false;
        }

        string ptvd = L2EffectUcEmitterParser.NormalizeGetVelocityDirectionFrom(emitter.GetVelocityDirectionFrom);
        return ptvd == "PTVD_StartPositionAndOwner" || ptvd == "PTVD_OwnerAndStartPosition";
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

    static void ComparePtvdMode(
        string assetPath,
        Material committed,
        Material expected,
        UcEmitterDefinition emitter,
        List<string> mismatches)
    {
        const string property = "_PtvdMode";
        if (!committed.HasProperty(property) || !expected.HasProperty(property))
        {
            mismatches.Add(assetPath + " missing _PtvdMode on committed or expected material");
            return;
        }

        float got = committed.GetFloat(property);
        float exp = expected.GetFloat(property);
        if (Mathf.Abs(got - exp) > 1e-4f)
        {
            mismatches.Add(
                assetPath +
                $" UC {emitter.ClassName}/{emitter.EmitterName} GetVelocityDirectionFrom={emitter.GetVelocityDirectionFrom}" +
                $" committed {property}={got} Configure {property}={exp}");
        }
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