using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ensures mesh/vert-mesh emitters with UC <c>UseRotationFrom=PTRS_Actor</c> bake
/// <c>_TransformMode=1</c> on unified MeshEmitter materials (generator parity guard).
/// </summary>
public sealed class UcMeshPtrsActorTransformModeParityEditModeTests
{
    const string MeshShaderName = "L2/Effects/MeshEmitter";

    // Emitter-less .uc stubs (same set as QuestArrowVelocityScaleEditModeTests).
    static readonly HashSet<string> UnparseableUcAllowlist = new(StringComparer.OrdinalIgnoreCase)
    {
        "Assets/Resources/Data/Effects/m_u006_d_v24/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v101/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v19/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v314/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v343/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v369/s_u003_d.uc",
        "Assets/Resources/Data/Effects/s_u003_d_v56/s_u003_d.uc",
    };

    [Test]
    public void Every_mesh_emitter_material_transform_mode_matches_uc_use_rotation_from()
    {
        IReadOnlyDictionary<string, string> ucToEffectFolder = BuildUcToEffectAssetFolderMap();
        var mismatches = new List<string>();
        var missingMaterials = new List<string>();
        var ptrsWrongShader = new List<string>();
        var unparseable = new List<string>();
        var staleUnparseableAllowlist = new List<string>(UnparseableUcAllowlist);
        int testedMeshEmitters = 0;
        int testedPtrsActorMeshEmitters = 0;

        string effectsRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources/Data/Effects"));
        string[] ucFiles = Directory.GetFiles(effectsRoot, "*.uc", SearchOption.AllDirectories);

        foreach (string fullPath in ucFiles)
        {
            string ucAssetPath = "Assets/" + Path.GetRelativePath(Application.dataPath, fullPath).Replace('\\', '/');
            if (!L2EffectUcEmitterParser.TryParseFile(ucAssetPath, out List<UcEmitterDefinition> emitters, out string parseError))
            {
                if (!staleUnparseableAllowlist.Remove(ucAssetPath))
                {
                    unparseable.Add(ucAssetPath + ": " + parseError);
                }
                continue;
            }

            foreach (UcEmitterDefinition emitter in emitters)
            {
                if (emitter == null ||
                    !L2EffectGeneratorMaterialConfigurator.IsMeshEmitter(emitter.ClassName))
                {
                    continue;
                }

                bool expectsPtrs = string.Equals(
                    L2EffectUcEmitterParser.NormalizeUseRotationFrom(emitter.UseRotationFrom),
                    "PTRS_Actor",
                    StringComparison.OrdinalIgnoreCase);
                float expectedMode = expectsPtrs ? 1f : 0f;

                string effectFolder = ResolveEffectOutputFolder(ucAssetPath, ucToEffectFolder);
                List<string> matPaths = ResolveEmitterMaterialPaths(effectFolder, emitter.EmitterName, ucAssetPath).ToList();
                if (matPaths.Count == 0)
                {
                    if (expectsPtrs)
                    {
                        missingMaterials.Add(
                            ucAssetPath + " / " + emitter.EmitterName + " (folder " + effectFolder + "): no .mat");
                    }

                    continue;
                }

                foreach (string matAssetPath in matPaths)
                {
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
                    if (mat == null)
                    {
                        missingMaterials.Add(ucAssetPath + " / " + emitter.EmitterName + " -> " + matAssetPath);
                        continue;
                    }

                    if (mat.shader == null || mat.shader.name != MeshShaderName)
                    {
                        if (expectsPtrs)
                        {
                            string shaderName = mat.shader != null ? mat.shader.name : "<null>";
                            ptrsWrongShader.Add(
                                ucAssetPath + " / " + emitter.EmitterName + " -> " + matAssetPath +
                                ": expects " + MeshShaderName + " but got " + shaderName);
                        }

                        continue;
                    }

                    testedMeshEmitters++;
                    if (expectsPtrs)
                        testedPtrsActorMeshEmitters++;
                    float mode = mat.GetFloat("_TransformMode");
                    if (Mathf.Abs(mode - expectedMode) > 1e-5f)
                    {
                        mismatches.Add(
                            matAssetPath + ": _TransformMode=" + mode + " expected " + expectedMode +
                            " (UseRotationFrom=" + emitter.UseRotationFrom + ") — " +
                            ucAssetPath + " emitter " + emitter.EmitterName);
                    }
                }
            }
        }

        Assert.Greater(testedMeshEmitters, 0, "No mesh emitter materials were checked under Assets/Resources/Data/Effects.");
        Assert.Greater(testedPtrsActorMeshEmitters, 0,
            "No PTRS_Actor mesh emitter materials were checked under Assets/Resources/Data/Effects.");
        Assert.IsEmpty(ptrsWrongShader,
            "PTRS_Actor mesh emitters must use " + MeshShaderName + ":\n" + string.Join("\n", ptrsWrongShader));
        Assert.IsEmpty(missingMaterials,
            "Missing materials for mesh emitters:\n" + string.Join("\n", missingMaterials));
        Assert.IsEmpty(mismatches,
            "UC ↔ material _TransformMode parity failures:\n" + string.Join("\n", mismatches));
        Assert.IsEmpty(unparseable,
            "Unparseable .uc files under Assets/Resources/Data/Effects:\n" + string.Join("\n", unparseable));
        Assert.IsEmpty(staleUnparseableAllowlist,
            "Remove fixed entries from UnparseableUcAllowlist:\n" + string.Join("\n", staleUnparseableAllowlist));
    }

    [Test]
    public void Berserker_spirit_1062_fury_meshes_are_ptrs_actor_in_material()
    {
        const string folder = "Assets/Resources/Data/Effects/bl_berserker_spirit_v1062/bl_berserker_spirit_ta";
        AssertMaterialTransformMode(folder + "/MeshEmitter4.mat", 1f);
        AssertMaterialTransformMode(folder + "/MeshEmitter5.mat", 1f);
        AssertMaterialTransformMode(folder + "/MeshEmitter5_sub1.mat", 1f);
    }

    static void AssertMaterialTransformMode(string matPath, float expected)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Assert.NotNull(mat, "Material missing: " + matPath);
        Assert.AreEqual(MeshShaderName, mat.shader.name, matPath + " shader");
        Assert.AreEqual(expected, mat.GetFloat("_TransformMode"), 1e-5f, matPath + " _TransformMode");
    }

    static string ResolveEffectOutputFolder(
        string ucAssetPath,
        IReadOnlyDictionary<string, string> ucToEffectFolder)
    {
        if (ucToEffectFolder.TryGetValue(ucAssetPath, out string planned) &&
            AssetDatabase.IsValidFolder(planned))
        {
            return planned;
        }

        string ucDir = Path.GetDirectoryName(ucAssetPath)?.Replace('\\', '/');
        string stem = Path.GetFileNameWithoutExtension(ucAssetPath);
        string byStem = ucDir + "/" + stem;
        if (AssetDatabase.IsValidFolder(byStem))
        {
            return byStem;
        }

        return ucDir;
    }

    static IReadOnlyDictionary<string, string> BuildUcToEffectAssetFolderMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string effectsFullRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources/Data/Effects"));
        var packRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string full in Directory.GetFiles(effectsFullRoot, "*.uc", SearchOption.AllDirectories))
        {
            string dir = Path.GetDirectoryName(full)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(dir))
            {
                packRoots.Add(dir);
            }
        }

        foreach (string fullRoot in packRoots)
        {
            string assetRoot = "Assets/" + Path.GetRelativePath(Application.dataPath, fullRoot).Replace('\\', '/');
            if (!L2EffectGeneratorFolderBuilder.TryPlanFromFolder(
                    assetRoot,
                    Path.GetFileName(assetRoot),
                    preferredSkillId: 0,
                    out L2EffectGeneratorFolderBuilder.BuildResult plan,
                    requireUniqueSkillId: false))
            {
                continue;
            }

            for (int i = 0; i < plan.Planned.Count; i++)
            {
                L2EffectGeneratorFolderBuilder.PlannedFolder planned = plan.Planned[i];
                if (!string.IsNullOrEmpty(planned.SourceUcPath) && !string.IsNullOrEmpty(planned.AssetPath))
                {
                    map[planned.SourceUcPath] = planned.AssetPath;
                }
            }
        }

        return map;
    }

    static IEnumerable<string> ResolveEmitterMaterialPaths(
        string effectAssetFolder,
        string emitterName,
        string ucAssetPath)
    {
        if (string.IsNullOrEmpty(effectAssetFolder))
        {
            yield break;
        }

        bool any = false;
        foreach (string mat in EnumerateEmitterMaterialsInFolder(effectAssetFolder, emitterName))
        {
            any = true;
            yield return mat;
        }

        if (any || string.IsNullOrEmpty(ucAssetPath))
        {
            yield break;
        }

        string ucDir = Path.GetDirectoryName(ucAssetPath)?.Replace('\\', '/');
        if (string.IsNullOrEmpty(ucDir) || !AssetDatabase.IsValidFolder(ucDir))
        {
            yield break;
        }

        foreach (string sub in AssetDatabase.GetSubFolders(ucDir))
        {
            foreach (string mat in EnumerateEmitterMaterialsInFolder(sub, emitterName))
            {
                yield return mat;
            }
        }
    }

    static IEnumerable<string> EnumerateEmitterMaterialsInFolder(string effectAssetFolder, string emitterName)
    {
        string folderFull = Path.GetFullPath(Path.Combine(Application.dataPath, "..", effectAssetFolder));
        if (!Directory.Exists(folderFull))
        {
            yield break;
        }

        string primary = effectAssetFolder + "/" + emitterName + ".mat";
        if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", primary))))
        {
            yield return primary;
        }

        foreach (string file in Directory.GetFiles(folderFull, emitterName + "_sub*.mat"))
        {
            yield return effectAssetFolder + "/" + Path.GetFileName(file);
        }
    }
}