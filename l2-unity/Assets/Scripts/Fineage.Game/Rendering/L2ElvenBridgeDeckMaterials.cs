using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Elven Village (21_19) BSP/static bridge decks use solid oren_hev_t shaders (TwoSided, ZWrite, no AlphaTest).
/// Committed mats must stay URP Lit opaque with Cull Off — see tools/interlude/fixtures/elven_village/21_19.
/// </summary>
public static class L2ElvenBridgeDeckMaterials
{
    static readonly HashSet<string> DeckMaterialNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "elf_vi_117",
        "elf_vi_0002",
        "elf_vi_001",
        "elf_vi_003",
        "elf_vi_004",
        "elf_vi_024",
        "elf_vi_027",
    };

    public static bool IsDeckMaterial(string materialName) =>
        !string.IsNullOrEmpty(materialName) && DeckMaterialNames.Contains(L2TwoSidedMaterials.BaseName(materialName));

    /// <summary>For baked map tiles (BSP Brushes / StaticMeshes) at load time.</summary>
    public static void BindHierarchy(GameObject root)
    {
        if (root == null)
            return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;
            Material[] mats = renderer.sharedMaterials;
            if (mats == null)
                continue;
            bool changed = false;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] == null || !IsDeckMaterial(mats[m].name))
                    continue;
                Material next = mats[m];
                if (NormalizeDeckMaterial(next))
                {
                    mats[m] = next;
                    changed = true;
                }
            }
            if (changed)
                renderer.sharedMaterials = mats;
        }
    }

    /// <summary>Returns true when material state was corrected.</summary>
    public static bool NormalizeDeckMaterial(Material material)
    {
        if (material == null || !IsDeckMaterial(material.name))
            return false;
        if (material.shader == null
            || material.shader.name.IndexOf("Universal Render Pipeline/Lit", StringComparison.Ordinal) < 0)
            return false;

        bool changed = false;
        if (material.IsKeywordEnabled("_ALPHATEST_ON"))
        {
            material.DisableKeyword("_ALPHATEST_ON");
            changed = true;
        }
        if (material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"))
        {
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            changed = true;
        }
        if (material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0.5f)
        {
            material.SetFloat("_Surface", 0f);
            changed = true;
        }
        if (material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f)
        {
            material.SetFloat("_AlphaClip", 0f);
            changed = true;
        }
        if (material.HasProperty("_ZWrite") && material.GetFloat("_ZWrite") < 0.5f)
        {
            material.SetFloat("_ZWrite", 1f);
            changed = true;
        }
        if (material.HasProperty("_SrcBlend") && material.GetFloat("_SrcBlend") > 1.5f)
        {
            material.SetFloat("_SrcBlend", 1f);
            changed = true;
        }
        if (material.HasProperty("_DstBlend") && material.GetFloat("_DstBlend") > 0.5f)
        {
            material.SetFloat("_DstBlend", 0f);
            changed = true;
        }
        if (material.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.AlphaTest)
        {
            material.renderQueue = -1;
            changed = true;
        }
        if (material.GetTag("RenderType", true, "Opaque") != "Opaque")
        {
            material.SetOverrideTag("RenderType", "Opaque");
            changed = true;
        }
        if (material.HasProperty("_Cull"))
        {
            float want = L2TwoSidedMaterials.CullOff;
            if (Mathf.Abs(material.GetFloat("_Cull") - want) > 0.01f)
            {
                material.SetFloat("_Cull", want);
                changed = true;
            }
        }
        if (!material.doubleSidedGI)
        {
            material.doubleSidedGI = true;
            changed = true;
        }
        return changed;
    }
}