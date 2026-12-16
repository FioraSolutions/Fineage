#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Writes the UE2 props of a foliage material onto its serialized <c>.mat</c> with the same
/// evaluator and the same Apply the runtime uses (<see cref="L2Ue2MaterialChain"/> +
/// <see cref="L2Ue2ChainMaterialBind"/>). The committed leaf <c>.mat</c> files are a cache of
/// that evaluation, not a second source of truth; this is the one way to refresh them.
/// A material whose props cannot be resolved throws naming the material and its asset path.
/// </summary>
public static class L2FoliageMaterialRebake
{
    /// <summary>Evaluates the props for <paramref name="material"/> and applies them via <see cref="L2Ue2ChainMaterialBind"/>.</summary>
    public static void Apply(Material material) => RebindFromProps(material);

    public static void RebindFromProps(Material material, bool waterUvFromMesh = false)
    {
        if (material == null)
            throw new ArgumentNullException(nameof(material));
        string path = AssetDatabase.GetAssetPath(material);
        string id = MaterialId(material, path);

        if (!L2TwoSidedMaterials.TryGetChainProps(material, out string name, out IReadOnlyDictionary<string, string> props))
        {
            throw new InvalidOperationException(
                "[FoliageRebake] " + id + " has no UE2 props in Data/Meta/Materials/ue2-props-index.tsv; "
                + "expected Data/Textures/<package>/<Group>/" + material.name + ".props.txt");
        }

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        if (eval.Errors.Count > 0)
        {
            throw new InvalidOperationException(
                "[FoliageRebake] " + id + " props evaluation failed: " + string.Join("; ", eval.Errors));
        }

        L2Ue2ChainMaterialBind.ApplyEvaluated(material, eval, 0f, _ => null, id, waterUvFromMesh);
        EditorUtility.SetDirty(material);
    }

    static string MaterialId(Material material, string path) =>
        "material " + material.name + " (" + path + ")";

    /// <summary>Login vista and other lobby foliage packages (<see cref="LoginForestPresenter.TextureRoots"/>).</summary>
    public static readonly string[] LoginTextureMaterialRoots =
    {
        "Assets/Resources/Data/Textures/L2_Lobby_T/Materials",
        "Assets/Resources/Data/Textures/Primitive_FieldOBJ_T/Materials",
        "Assets/Resources/Data/Textures/field_deco_T/Materials",
        "Assets/Resources/Data/Textures/oren_tree_t/Materials",
        "Assets/Resources/Data/Textures/speaking_tree_t/Materials",
        "Assets/Resources/Data/Textures/V_Obj_T/Materials",
        "Assets/Resources/Data/Textures/dion_tree_t/Materials",
        "Assets/Resources/Data/Textures/FX_E_T/Materials",
        "Assets/Resources/Data/StaticMeshes/Primitive_FieldOBJ_S/Materials",
        "Assets/Resources/Data/StaticMeshes/field_deco_S/Materials",
        "Assets/Resources/Data/StaticMeshes/L2_Lobby/Materials",
    };

    [MenuItem("L2/World/Trees/Rebake leaf materials from UE2 props")]
    public static void RebakeAllLeafMaterials()
    {
        int applied = RebakeOpacityShaderMaterials(new[] { "Assets/Resources/Data" }, onlyExistingLeafShader: true);
        AssetDatabase.SaveAssets();
        Debug.Log("[FoliageRebake] leaf materials rebaked: " + applied);
    }

    [MenuItem("L2/World/Trees/Rebake login opacity materials from UE2 props")]
    public static void RebakeLoginOpacityMaterialsMenu()
    {
        int applied = RebakeOpacityShaderMaterials(LoginTextureMaterialRoots, onlyExistingLeafShader: false);
        AssetDatabase.SaveAssets();
        Debug.Log("[FoliageRebake] login opacity materials rebaked: " + applied);
    }

    /// <summary>
    /// Batch: -executeMethod L2FoliageMaterialRebake.RunLoginOpacityCli
    /// Rebakes every material under <see cref="LoginTextureMaterialRoots"/> whose UE2 Shader props carry an Opacity slot.
    /// </summary>
    public static void RunLoginOpacityCli()
    {
        try
        {
            int applied = RebakeOpacityShaderMaterials(LoginTextureMaterialRoots, onlyExistingLeafShader: false);
            AssetDatabase.SaveAssets();
            Debug.Log("[FoliageRebake] RunLoginOpacityCli applied=" + applied);
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw;
        }
    }

    public static int RebakeOpacityShaderMaterials(
        IReadOnlyList<string> searchRoots,
        bool onlyExistingLeafShader)
    {
        if (searchRoots == null || searchRoots.Count == 0)
            throw new InvalidOperationException("[FoliageRebake] searchRoots empty");
        int applied = 0;
        for (int r = 0; r < searchRoots.Count; r++)
        {
            string root = searchRoots[r];
            if (!AssetDatabase.IsValidFolder(root))
                throw new InvalidOperationException("[FoliageRebake] missing search root folder " + root);
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { root });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                    throw new InvalidOperationException("[FoliageRebake] material asset missing at " + path);
                if (onlyExistingLeafShader && !L2Ue2MaterialApply.IsLeafShader(material.shader))
                    continue;
                if (!L2TwoSidedMaterials.TryGetChainProps(material, out string name, out IReadOnlyDictionary<string, string> props))
                    continue;
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
                if (string.IsNullOrEmpty(eval.OpacityTexture))
                    continue;
                if (eval.Errors.Count > 0)
                {
                    throw new InvalidOperationException(
                        "[FoliageRebake] material " + name + " (" + path + ") props evaluation failed: "
                        + string.Join("; ", eval.Errors));
                }
                RebindFromProps(material, waterUvFromMesh: true);
                applied++;
            }
        }

        return applied;
    }
}
#endif