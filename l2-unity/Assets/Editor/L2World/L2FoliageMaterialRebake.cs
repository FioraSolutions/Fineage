#if UNITY_EDITOR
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

        if (!L2TwoSidedMaterials.TryGetChainProps(material, out string name, out string propsPackage,
                out IReadOnlyDictionary<string, string> props))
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

    [MenuItem("L2/World/Trees/Rebake leaf materials from UE2 props")]
    public static void RebakeAllLeafMaterials()
    {
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Resources/Data" });
        int applied = 0;
        int failed = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || !ShouldRebake(material))
                continue;
            if (TryApply(material, out string error))
                applied++;
            else
            {
                failed++;
                Debug.LogError(error);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[FoliageRebake] foliage materials rebaked: " + applied + ", failed: " + failed);
    }

    static bool ShouldRebake(Material material)
    {
        if (L2Ue2MaterialApply.IsLeafShader(material.shader)
            || L2Ue2MaterialApply.IsGrassShader(material.shader))
            return true;
        if (!L2TwoSidedMaterials.TryGetChainProps(material, out string name, out string propsPackage,
                out IReadOnlyDictionary<string, string> props))
            return false;
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(name, props);
        return eval.Errors.Count == 0
            && (L2Ue2MaterialApply.UsesGrassShader(eval, propsPackage)
                || eval.AlphaTest
                || L2Ue2MaterialApply.IsBlended(eval));
    }
}
#endif
