using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One binding path for every L2 water material and every water surface mesh.
///
/// The original client draws water with Engine.u Shader/FinalBlend objects whose
/// parameters live in the committed UE2 props chain:
///
///   WaterShader01      Diffuse = Combiner'reflection' -> Combiner'ocn_s' + 'com'
///                      Opacity = Texture'base1'
///   WaterShaderPan01   Diffuse/Opacity = TexPanner'TexPanner1'
///   ssq_water_01sh     Diffuse = TexOscillator'ssq_water_01_tex', Opacity = Water01
///   elf_water_01sh     Diffuse/Opacity = Texture'elf_fallwater02', SpecMask panner
///   z_water01          Diffuse = Texture'interior_Aa_Water01_Ref'
///
/// Both live in <see cref="L2Ue2MaterialChain"/>; the difference is that water is
/// drawn by the dedicated <see cref="ShaderName"/> family (BSPAmbient * 2, alpha
/// from the Opacity slot) instead of the generic world chain. Selecting the
/// shader, filling its slots and rejecting a non-water shader happen here, once,
/// so the editor bake, the CI guard and the edit-mode tests share one rule.
///
/// A material whose chain is water but whose shader is not in the family is an
/// error naming the material and the shader. Nothing is silently re-bound to a
/// default look.
/// </summary>
public static class L2WaterMaterial
{
    public const string ShaderName = "L2/World/WaterModulate2X";
    public const string ShaderPrefix = "L2/World/Water";

    /// <summary>
    /// Material basenames the original client exports from the water Shader /
    /// FinalBlend chains. A basename outside this set is not water even when the
    /// chain happens to be translucent.
    /// </summary>
    static readonly HashSet<string> KnownWaterMaterials = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "WaterShader01",
        "WaterShaderPan01",
        "WaterFinal",
        "ssq_water_01sh",
        "elf_water_01sh",
        "evil_fallwater_sh",
        "z_water01",
        "interior_b_orc_water01_op",
    };

    /// <summary>Water chains that sample the 20-frame ocean atlas (WaterShader01).</summary>
    static readonly HashSet<string> AtlasMaterials = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "WaterShader01",
    };

    // Original texture references from the props chain, in package.name form.
    const string AtlasReference = "WaterSurfaceSet.ocean_atlas";
    const string Base1Reference = "WaterSurfaceSet.base1";

    public static bool IsWaterShader(string shaderName)
    {
        return !string.IsNullOrEmpty(shaderName)
               && shaderName.StartsWith(ShaderPrefix, StringComparison.Ordinal);
    }

    public static bool IsWaterMaterialName(string materialName)
    {
        return !string.IsNullOrEmpty(materialName) && KnownWaterMaterials.Contains(BaseName(materialName));
    }

    public static bool IsAtlasMaterial(string materialName)
    {
        return !string.IsNullOrEmpty(materialName) && AtlasMaterials.Contains(BaseName(materialName));
    }

    /// <summary>
    /// Fill an already-assigned water material from its evaluated chain.
    /// <paramref name="resolve"/> maps a props texture reference to a Texture; a
    /// missing texture is the caller's error to report (same contract as
    /// <see cref="L2Ue2MaterialApply"/>).
    /// </summary>
    /// <param name="uvFromMesh">
    /// The mesh carries the original brush <c>TextureU</c>/<c>TextureV</c>
    /// projection in TEXCOORD0 (WaterVolume surfaces). Water sheets without a
    /// brush projection (Ertheia) keep the world-space sheet UV.
    /// </param>
    public static bool Bind(Material material, L2Ue2MaterialChain.Eval eval, Func<string, Texture> resolve,
        string context, bool uvFromMesh)
    {
        if (material == null)
            return false;
        if (eval == null)
        {
            Debug.LogError("[Water] " + context + ": no evaluated chain for material " + material.name);
            return false;
        }
        if (!IsWaterMaterialName(eval.MaterialName))
        {
            Debug.LogError("[Water] " + context + ": material " + eval.MaterialName
                           + " is not one of the original water materials (" + string.Join(", ", KnownWaterMaterials) + ")");
            return false;
        }

        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError("[Water] " + context + ": shader " + ShaderName + " is missing; cannot bind material " + eval.MaterialName);
            return false;
        }

        bool atlas = IsAtlasMaterial(eval.MaterialName);
        material.shader = shader;
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetFloat("_Cull", L2TwoSidedMaterials.CullFor(eval.TwoSided));
        material.SetFloat("_Cutoff", eval.HasAlphaRef ? eval.AlphaRef / 255f : 0f);
        material.SetFloat("_AtlasMode", atlas ? 1f : 0f);
        material.SetFloat("_UvFromMesh", uvFromMesh ? 1f : 0f);
        material.SetFloat("_AlphaFromDetail", AlphaFromDetail(eval) ? 1f : 0f);
        ApplyUvMod(material, eval);

        Texture waterMap;
        Texture detailMap;
        if (atlas)
        {
            waterMap = resolve(AtlasReference);
            detailMap = resolve(Base1Reference);
            if (waterMap == null)
                Debug.LogError("[Water] " + context + ": material " + eval.MaterialName + " ocean atlas " + AtlasReference + " missing");
            if (detailMap == null)
                Debug.LogError("[Water] " + context + ": material " + eval.MaterialName + " opacity texture " + Base1Reference + " missing");
        }
        else
        {
            // "The chain names no sheet" and "the named sheet is not in the
            // project" are different faults; report each as itself.
            if (string.IsNullOrEmpty(eval.DiffuseTexture))
            {
                Debug.LogError("[Water] " + context + ": material " + eval.MaterialName + " has no diffuse sheet in its chain");
                waterMap = null;
            }
            else
            {
                waterMap = resolve(eval.DiffuseTexture);
                if (waterMap == null)
                    Debug.LogError("[Water] " + context + ": material " + eval.MaterialName
                                   + " diffuse texture " + eval.DiffuseTexture + " missing");
            }
            detailMap = string.IsNullOrEmpty(eval.OpacityTexture) ? waterMap : resolve(eval.OpacityTexture);
            if (!string.IsNullOrEmpty(eval.OpacityTexture) && detailMap == null)
                Debug.LogError("[Water] " + context + ": material " + eval.MaterialName
                               + " opacity texture " + eval.OpacityTexture + " missing");
        }

        if (material.HasProperty("_WaterMap"))
            material.SetTexture("_WaterMap", waterMap);
        if (material.HasProperty("_DetailMap"))
            material.SetTexture("_DetailMap", detailMap);
        return true;
    }

    /// <summary>
    /// Original alpha for the single-sheet chains comes from the Opacity slot.
    /// When Opacity is the diffuse itself (WaterShaderPan01, elf_water_01sh) the
    /// sheet's own alpha is the mask, so sampling _DetailMap for alpha would be
    /// the same texture twice — the flag keeps that explicit.
    /// </summary>
    static bool AlphaFromDetail(L2Ue2MaterialChain.Eval eval)
    {
        return !string.IsNullOrEmpty(eval.OpacityTexture)
               && !string.IsNullOrEmpty(eval.DiffuseTexture)
               && !string.Equals(eval.OpacityTexture, eval.DiffuseTexture, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Copy the chain's pan/oscillator into the shader's UV properties.</summary>
    static void ApplyUvMod(Material material, L2Ue2MaterialChain.Eval eval)
    {
        L2Ue2MaterialChain.UvMod uv = eval.DiffuseUv;
        SetFloat(material, "_ScaleU", uv.ScaleU == 0f ? 1f : uv.ScaleU);
        SetFloat(material, "_ScaleV", uv.ScaleV == 0f ? 1f : uv.ScaleV);
        SetFloat(material, "_OffsetU", uv.OffsetU);
        SetFloat(material, "_OffsetV", uv.OffsetV);
        SetFloat(material, "_PanU", uv.PanU);
        SetFloat(material, "_PanV", uv.PanV);
        SetFloat(material, "_Oscillate", uv.Oscillate ? 1f : 0f);
        SetFloat(material, "_OscUType", uv.OscUType);
        SetFloat(material, "_OscVType", uv.OscVType);
        SetFloat(material, "_OscURate", uv.OscURate);
        SetFloat(material, "_OscVRate", uv.OscVRate);
        SetFloat(material, "_OscUPhase", uv.OscUPhase);
        SetFloat(material, "_OscVPhase", uv.OscVPhase);
        SetFloat(material, "_OscUAmp", uv.OscUAmp);
        SetFloat(material, "_OscVAmp", uv.OscVAmp);
        SetFloat(material, "_OscUOffset", uv.OscUOffset);
        SetFloat(material, "_OscVOffset", uv.OscVOffset);
    }

    static void SetFloat(Material material, string name, float value)
    {
        if (material.HasProperty(name))
            material.SetFloat(name, value);
    }

    public static string BaseName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;
        const string suffix = " (Instance)";
        return name.EndsWith(suffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - suffix.Length)
            : name;
    }
}
