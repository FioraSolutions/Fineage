#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes the UE2 props of a foliage material onto its serialized <c>.mat</c> with the same
/// evaluator and the same Apply the runtime uses (<see cref="L2Ue2MaterialChain"/> +
/// <see cref="L2Ue2MaterialApply"/>). The committed leaf <c>.mat</c> files are a cache of
/// that evaluation, not a second source of truth; this is the one way to refresh them.
/// A material whose props cannot be resolved is an error naming the material and its asset
/// path. Nothing is guessed and no state is set by hand here.
/// </summary>
public static class L2FoliageMaterialRebake
{
    /// <summary>Evaluates the props for <paramref name="material"/> and applies them. Returns false with an error naming the material.</summary>
    public static bool TryApply(Material material, out string error)
    {
        error = null;
        string path = AssetDatabase.GetAssetPath(material);
        string id = "material " + (material != null ? material.name : "<null>") + " (" + path + ")";
        if (material == null)
        {
            error = "[FoliageRebake] " + id + " is null";
            return false;
        }

        if (!L2TwoSidedMaterials.TryGetChainProps(material, out string name, out IReadOnlyDictionary<string, string> props))
        {
            error = "[FoliageRebake] " + id + " has no UE2 props in Data/Meta/Materials/ue2-props-index.tsv; "
                + "expected Data/Textures/<package>/<Group>/" + material.name + ".props.txt";
            return false;
        }

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        if (eval.Errors.Count > 0)
        {
            error = "[FoliageRebake] " + id + " props evaluation failed: " + string.Join("; ", eval.Errors);
            return false;
        }

        L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null);
        EditorUtility.SetDirty(material);
        return true;
    }

    /// <summary>Login vista and other lobby foliage packages (<see cref="LoginForestPresenter.TextureRoots"/>).</summary>
    public static readonly string[] LoginTextureMaterialRoots =
    {
        "Assets/Resources/Data/Textures/L2_Lobby_T/Materials",
        "Assets/Resources/Data/Textures/Primitive_FieldOBJ_T/Materials",
        "Assets/Resources/Data/Textures/field_deco_T/Materials",
        "Assets/Resources/Data/Textures/field_deco_S/Materials",
        "Assets/Resources/Data/Textures/oren_tree_t/Materials",
        "Assets/Resources/Data/Textures/speaking_tree_t/Materials",
        "Assets/Resources/Data/Textures/V_Obj_T/Materials",
        "Assets/Resources/Data/Textures/dion_tree_t/Materials",
        "Assets/Resources/Data/Textures/FX_E_T/Materials",
        "Assets/Resources/Data/Textures/lobby_terrain_t/Materials",
        "Assets/Resources/Data/StaticMeshes/Primitive_FieldOBJ_S/Materials",
        "Assets/Resources/Data/StaticMeshes/field_deco_S/Materials",
        "Assets/Resources/Data/StaticMeshes/L2_Lobby/Materials",
    };

    [MenuItem("L2/World/Trees/Rebake leaf materials from UE2 props")]
    public static void RebakeAllLeafMaterials()
    {
        int failed;
        int applied = RebakeOpacityShaderMaterials(new[] { "Assets/Resources/Data" }, out failed, onlyExistingLeafShader: true);
        AssetDatabase.SaveAssets();
        Debug.Log("[FoliageRebake] leaf materials rebaked: " + applied + ", failed: " + failed);
    }

    [MenuItem("L2/World/Trees/Rebake login opacity materials from UE2 props")]
    public static void RebakeLoginOpacityMaterialsMenu()
    {
        int failed;
        int applied = RebakeOpacityShaderMaterials(LoginTextureMaterialRoots, out failed, onlyExistingLeafShader: false);
        AssetDatabase.SaveAssets();
        Debug.Log("[FoliageRebake] login opacity materials rebaked: " + applied + ", failed: " + failed);
    }

    /// <summary>
    /// Batch: -executeMethod L2FoliageMaterialRebake.RunLoginOpacityCli
    /// Rebakes every material under <see cref="LoginTextureMaterialRoots"/> whose UE2 Shader props carry an Opacity slot.
    /// </summary>
    public static void RunLoginOpacityCli()
    {
        int failed;
        int applied = RebakeOpacityShaderMaterials(LoginTextureMaterialRoots, out failed, onlyExistingLeafShader: false);
        AssetDatabase.SaveAssets();
        Debug.Log("[FoliageRebake] RunLoginOpacityCli applied=" + applied + " failed=" + failed);
        if (Application.isBatchMode)
            EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    public static int RebakeOpacityShaderMaterials(
        IReadOnlyList<string> searchRoots,
        out int failed,
        bool onlyExistingLeafShader)
    {
        failed = 0;
        int applied = 0;
        if (searchRoots == null || searchRoots.Count == 0)
            throw new InvalidOperationException("[FoliageRebake] searchRoots empty");
        for (int r = 0; r < searchRoots.Count; r++)
        {
            string root = searchRoots[r];
            if (!AssetDatabase.IsValidFolder(root))
                continue;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { root });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                    continue;
                if (onlyExistingLeafShader && !L2Ue2MaterialApply.IsLeafShader(material.shader))
                    continue;
                if (!L2TwoSidedMaterials.TryGetChainProps(material, out string name, out IReadOnlyDictionary<string, string> props))
                    continue;
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
                if (eval.Errors.Count > 0 || string.IsNullOrEmpty(eval.OpacityTexture))
                    continue;
                if (TryApply(material, out string error))
                    applied++;
                else
                {
                    failed++;
                    Debug.LogError(error);
                }
            }
        }

        return applied;
    }
}
#endif
