using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Single dispatch from a evaluated UE2 Shader chain onto a <see cref="Material"/>.
/// Original water Shader/FinalBlend materials use <see cref="L2WaterMaterial.Bind"/>; every
/// other chain uses <see cref="L2Ue2MaterialApply.Apply"/>. Editor bakes, rebakes and edit-mode
/// parity tests call this instead of choosing the writer themselves.
/// </summary>
public static class L2Ue2ChainMaterialBind
{
    /// <summary>
    /// Material basenames the original client exports from water Shader / FinalBlend chains.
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

    /// <summary>True when <paramref name="materialName"/> is one of the committed water chains.</summary>
    public static bool IsWaterChain(string materialName)
    {
        return !string.IsNullOrEmpty(materialName)
               && KnownWaterMaterials.Contains(L2WaterMaterial.BaseName(materialName));
    }

    /// <summary>
    /// Writes <paramref name="eval"/> onto <paramref name="material"/> through the family-specific
    /// binder. A water bind failure throws naming <paramref name="context"/>.
    /// </summary>
    public static void ApplyEvaluated(
        Material material,
        L2Ue2MaterialChain.Eval eval,
        float time,
        Func<string, Texture> textures,
        string context,
        bool waterUvFromMesh)
    {
        if (material == null)
            throw new ArgumentNullException(nameof(material));
        if (eval == null)
            throw new ArgumentNullException(nameof(eval));
        if (textures == null)
            throw new ArgumentNullException(nameof(textures));

        if (IsWaterChain(eval.MaterialName))
        {
            if (!L2WaterMaterial.Bind(material, eval, textures, context, waterUvFromMesh))
            {
                throw new InvalidOperationException(
                    "[Ue2Bind] " + context + ": water bind failed for material " + eval.MaterialName);
            }
            return;
        }

        L2Ue2MaterialApply.Apply(material, eval, time, textures);
    }
}