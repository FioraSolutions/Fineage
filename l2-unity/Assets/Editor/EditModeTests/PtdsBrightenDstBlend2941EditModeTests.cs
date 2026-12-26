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
/// Refs #2941 PR A: PTDS_Brighten / DrawStyle=6 must use One/OneMinusSrcColor (screen brighten),
/// not OneMinusSrcAlpha which draws opaque black squares on black RGB atlas cells.
/// </summary>
public sealed class PtdsBrightenDstBlend2941EditModeTests
{
    const string MoUltimateDefenceCaFolder =
        "Assets/Resources/Data/Effects/imported-missing/mo_ultimate_defence_ca/mo_ultimate_defence_ca";

    static readonly Regex SubMatSuffixRx = new Regex(@"_sub(?<slot>\d+)$", RegexOptions.Compiled);

    const int Pr2941PatchedMaterialCount = 68;

    [Test]
    public void Pr2941_patched_materials_blend_matches_material_configurator()
    {
        List<string> manifest = LoadPr2941MatAssetPathsFromDevDiff();
        Assert.AreEqual(Pr2941PatchedMaterialCount, manifest.Count, "pr2941_dst_blend_mat_paths.txt entry count");

        var mismatches = new List<string>();
        foreach (string assetPath in manifest)
        {
            if (!TryGetBrightenEmitterForMat(assetPath, out UcFileInfo info, out UcEmitterDefinition emitter, out int meshSlot))
            {
                mismatches.Add(assetPath + " (could not resolve PTDS_Brighten UC emitter)");
                continue;
            }

            Material committed = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (committed == null || committed.shader == null || !IsUnifiedEffectShader(committed.shader.name))
            {
                mismatches.Add(assetPath + " (missing or non-unified material)");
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
                CompareBlend(assetPath, committed, expected, emitter, mismatches);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        Assert.IsEmpty(
            mismatches,
            "PR A patched materials must match L2EffectGeneratorMaterialConfigurator _Src/_Dst blend:\n" +
            string.Join("\n", mismatches));
    }

    /// <summary>
    /// PR A only patches materials where Configure itself sets Dst=OneMinusSrcColor.
  /// Mesh emitters with UseMeshBlendMode (UE2 default) keep the mesh material blend when the
  /// VertMesh bank requests alpha blend — those stay on dev with Dst=OneMinusSrcAlpha.
    /// </summary>
    [Test]
    public void Pr2941_dst_ten_to_six_candidates_match_configurator_one_minus_src_color_dst()
    {
        List<string> manifest = LoadPr2941MatAssetPathsFromDevDiff();
        Assert.AreEqual(Pr2941PatchedMaterialCount, manifest.Count);

        var wrongKeeps = new List<string>();
        var skipped = new List<string>();
        foreach (string assetPath in manifest)
        {
            if (!TryGetBrightenEmitterForMat(assetPath, out UcFileInfo info, out UcEmitterDefinition emitter, out int meshSlot))
            {
                skipped.Add(assetPath + " (no UC emitter)");
                continue;
            }

            Material expected = BakeConfiguratorMaterial(info, emitter, meshSlot);
            if (expected == null)
            {
                skipped.Add(assetPath + " (Configure skipped)");
                continue;
            }

            try
            {
                float dst = expected.GetFloat("_DstBlend");
                if (Mathf.Abs(dst - (float)BlendMode.OneMinusSrcColor) > 1e-4f)
                {
                    wrongKeeps.Add(
                        assetPath +
                        $" Configure Dst={dst} UseMeshBlendMode={DescribeMeshBlendFlag(emitter)}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        Assert.IsEmpty(skipped, "Every manifest material must Configure for Dst audit:\n" + string.Join("\n", skipped));
        Assert.IsEmpty(
            wrongKeeps,
            "Materials changed 10→6 must all be ones where Configure sets BlendMode.OneMinusSrcColor:\n" +
            string.Join("\n", wrongKeeps));
    }

    [Test]
    public void Mo_ultimate_defence_ca_brighten_emitters_match_configurator()
    {
        const string ucAssetPath =
            "Assets/Resources/Data/Effects/imported-missing/mo_ultimate_defence_ca/mo_ultimate_defence_ca/mo_ultimate_defence_ca.uc";
        Assert.IsTrue(L2EffectUcEmitterParser.TryParseFileInfo(ucAssetPath, out UcFileInfo info, out _), ucAssetPath);

        string[] brightenEmitters = { "MeshEmitter40", "SpriteEmitter0", "SpriteEmitter56", "SpriteEmitter57" };
        var mismatches = new List<string>();

        foreach (string emitterName in brightenEmitters)
        {
            UcEmitterDefinition emitter = info.Emitters.Find(e => e.EmitterName == emitterName);
            Assert.IsNotNull(emitter, emitterName + " missing from UC");
            Assert.IsTrue(IsPtdsBrighten(emitter.DrawStyle), emitterName + " must be PTDS_Brighten");
            if (L2EffectGeneratorMaterialConfigurator.IsMeshEmitter(emitter.ClassName))
            {
                Assert.IsTrue(
                    emitter.HasUseMeshBlendMode && !emitter.UseMeshBlendMode,
                    emitterName + " must author UseMeshBlendMode=False (DrawStyle sets blend, not mesh material)");
            }

            string matPath = MoUltimateDefenceCaFolder + "/" + emitterName + ".mat";
            Material committed = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(committed, matPath);

            Material expected = BakeConfiguratorMaterial(info, emitter, 0);
            Assert.IsNotNull(expected);
            try
            {
                CompareBlend(matPath, committed, expected, emitter, mismatches);
                Assert.AreEqual(
                    (float)BlendMode.OneMinusSrcColor,
                    committed.GetFloat("_DstBlend"),
                    1e-4f,
                    matPath + " must stay OneMinusSrcColor after PR A");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
    }

    [Test]
    public void Mo_ultimate_defence_ca_sprite_emitter0_mat_is_one_minus_src_color()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MoUltimateDefenceCaFolder + "/SpriteEmitter0.mat");
        Assert.IsNotNull(mat, "SpriteEmitter0.mat missing");
        Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_SrcBlend"), "_SrcBlend");
        Assert.AreEqual(
            (float)BlendMode.OneMinusSrcColor,
            mat.GetFloat("_DstBlend"),
            "Ultimate Defence bang burst must use OneMinusSrcColor, not OneMinusSrcAlpha");
    }

    [Test]
    public void Configure_render_state_ptds_brighten_uses_one_minus_src_color_enum()
    {
        Shader meshShader = L2EffectGeneratorMaterialConfigurator.ResolveShader("MeshEmitter");
        Assert.IsNotNull(meshShader);

        var mat = new Material(meshShader);
        bool prevIgnoreLogs = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            var emitter = new UcEmitterDefinition
            {
                ClassName = "MeshEmitter",
                EmitterName = "BrightenDstRegression",
                DrawStyle = "6",
                UseMeshBlendMode = false,
                HasUseMeshBlendMode = true,
                RenderTwoSided = true,
            };
            L2EffectGeneratorMaterialConfigurator.Configure(mat, emitter, null, Texture2D.whiteTexture);
            Assert.AreEqual((float)BlendMode.One, mat.GetFloat("_SrcBlend"));
            Assert.AreEqual(
                (float)BlendMode.OneMinusSrcColor,
                mat.GetFloat("_DstBlend"),
                "Numeric DrawStyle=6 must map to BlendMode.OneMinusSrcColor via NormalizeDrawStyle");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = prevIgnoreLogs;
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Ptds_brighten_never_uses_one_minus_src_alpha_when_configurator_sets_one_minus_src_color()
    {
        string effectsDir = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");
        var bad = new List<string>();
        foreach (string ucDiskPath in Directory.GetFiles(effectsDir, "*.uc", SearchOption.AllDirectories))
        {
            UcFileInfo info = L2EffectUcEmitterParser.ParseFileText(File.ReadAllText(ucDiskPath));
            string ucDir = Path.GetDirectoryName(ucDiskPath);
            string ucStem = Path.GetFileNameWithoutExtension(ucDiskPath);

            foreach (UcEmitterDefinition emitter in info.Emitters)
            {
                if (!IsPtdsBrighten(emitter.DrawStyle))
                {
                    continue;
                }

                foreach (MaterialBinding binding in FindEmitterMaterialBindings(ucDir, ucStem, emitter.EmitterName))
                {
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(binding.AssetPath);
                    if (mat == null || !mat.HasProperty("_DstBlend") || !IsUnifiedEffectShader(mat.shader.name))
                    {
                        continue;
                    }

                    Material expected = BakeConfiguratorMaterial(info, emitter, binding.MeshSlotIndex);
                    if (expected == null)
                    {
                        continue;
                    }

                    try
                    {
                        float expDst = expected.GetFloat("_DstBlend");
                        float gotDst = mat.GetFloat("_DstBlend");
                        if (Mathf.Abs(expDst - (float)BlendMode.OneMinusSrcColor) < 1e-4f &&
                            Mathf.Abs(gotDst - (float)BlendMode.OneMinusSrcAlpha) < 0.1f)
                        {
                            bad.Add(
                                binding.AssetPath +
                                $" UseMeshBlendMode={DescribeMeshBlendFlag(emitter)}" +
                                " Configure expects OneMinusSrcColor but mat has OneMinusSrcAlpha");
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(expected);
                    }
                }
            }
        }

        Assert.IsEmpty(bad, string.Join("\n", bad));
    }

    static List<string> LoadPr2941MatAssetPathsFromDevDiff()
    {
        // Frozen list: git diff dev at PR creation time (68 mats, 10→6).
        var paths = new List<string>();
        string listPath = Path.Combine(
            Application.dataPath,
            "Editor/EditModeTests/pr2941_dst_blend_mat_paths.txt");
        if (File.Exists(listPath))
        {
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

        // Fallback when manifest missing (local dev): scan brighten mats.
        string effectsDir = Path.Combine(Application.dataPath, "Resources", "Data", "Effects");
        foreach (string ucDiskPath in Directory.GetFiles(effectsDir, "*.uc", SearchOption.AllDirectories))
        {
            UcFileInfo info = L2EffectUcEmitterParser.ParseFileText(File.ReadAllText(ucDiskPath));
            string ucDir = Path.GetDirectoryName(ucDiskPath);
            string ucStem = Path.GetFileNameWithoutExtension(ucDiskPath);
            foreach (UcEmitterDefinition emitter in info.Emitters)
            {
                if (!IsPtdsBrighten(emitter.DrawStyle))
                {
                    continue;
                }

                foreach (MaterialBinding binding in FindEmitterMaterialBindings(ucDir, ucStem, emitter.EmitterName))
                {
                    paths.Add(binding.AssetPath);
                }
            }
        }

        return paths;
    }

    static bool TryGetBrightenEmitterForMat(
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

        string[] ucCandidates = Directory.GetFiles(matDir, "*.uc");
        if (ucCandidates.Length == 0)
        {
            return false;
        }

        info = L2EffectUcEmitterParser.ParseFileText(File.ReadAllText(ucCandidates[0]));
        emitter = info.Emitters.Find(e => e.EmitterName == fileName);
        return emitter != null && IsPtdsBrighten(emitter.DrawStyle);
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
            // White texture + ignore LogError from missing External/cached atlases and VertMesh banks;
            // blend state under test comes from DrawStyle / UseMeshBlendMode, not resolved textures.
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

    static void CompareBlend(
        string assetPath,
        Material committed,
        Material expected,
        UcEmitterDefinition emitter,
        List<string> mismatches)
    {
        if (!committed.HasProperty("_SrcBlend") || !committed.HasProperty("_DstBlend"))
        {
            return;
        }

        float gotSrc = committed.GetFloat("_SrcBlend");
        float gotDst = committed.GetFloat("_DstBlend");
        float expSrc = expected.GetFloat("_SrcBlend");
        float expDst = expected.GetFloat("_DstBlend");

        if (Mathf.Abs(gotSrc - expSrc) > 1e-4f || Mathf.Abs(gotDst - expDst) > 1e-4f)
        {
            mismatches.Add(
                assetPath +
                $" UC {emitter.ClassName}/{emitter.EmitterName} DrawStyle={emitter.DrawStyle}" +
                $" UseMeshBlendMode={DescribeMeshBlendFlag(emitter)}" +
                $" committed Src/Dst={gotSrc}/{gotDst} Configure Src/Dst={expSrc}/{expDst}");
        }
    }

    static string DescribeMeshBlendFlag(UcEmitterDefinition emitter)
    {
        if (!L2EffectGeneratorMaterialConfigurator.IsMeshEmitter(emitter.ClassName))
        {
            return "n/a";
        }

        return emitter.HasUseMeshBlendMode
            ? emitter.UseMeshBlendMode.ToString().ToLowerInvariant()
            : "unset(default=true)";
    }

    static bool IsPtdsBrighten(string drawStyle)
    {
        return string.Equals(
            L2EffectUcEmitterParser.NormalizeDrawStyle(drawStyle),
            "PTDS_Brighten",
            StringComparison.OrdinalIgnoreCase);
    }

    static bool IsUnifiedEffectShader(string shaderName)
    {
        return shaderName == L2EffectGeneratorMaterialConfigurator.SpriteShaderName ||
               shaderName == L2EffectGeneratorMaterialConfigurator.MeshShaderName ||
               shaderName == L2EffectGeneratorMaterialConfigurator.BeamShaderName;
    }

    static IEnumerable<MaterialBinding> FindEmitterMaterialBindings(
        string ucDir,
        string ucStem,
        string emitterName)
    {
        foreach (string candidateDir in new[] { Path.Combine(ucDir, ucStem), ucDir })
        {
            if (!Directory.Exists(candidateDir))
            {
                continue;
            }

            string exact = Path.Combine(candidateDir, emitterName + ".mat");
            if (File.Exists(exact))
            {
                yield return new MaterialBinding(DiskPathToAssetPath(exact), 0);
            }

            foreach (string subPath in Directory.GetFiles(candidateDir, emitterName + "_sub*.mat"))
            {
                int slot = 0;
                string subName = Path.GetFileNameWithoutExtension(subPath);
                Match m = SubMatSuffixRx.Match(subName);
                if (m.Success)
                {
                    slot = int.Parse(m.Groups["slot"].Value);
                }

                yield return new MaterialBinding(DiskPathToAssetPath(subPath), slot);
            }
        }
    }

    static string DiskPathToAssetPath(string diskPath)
    {
        return "Assets" + diskPath.Substring(Application.dataPath.Length).Replace('\\', '/');
    }

    readonly struct MaterialBinding
    {
        public readonly string AssetPath;
        public readonly int MeshSlotIndex;

        public MaterialBinding(string assetPath, int meshSlotIndex)
        {
            AssetPath = assetPath;
            MeshSlotIndex = meshSlotIndex;
        }
    }
}