#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Committed <see cref="L2Ue2MaterialChain"/> props for effect mesh materials in
/// <c>LineageEffectsTextures</c> (plus bare-texture → shader aliases).
/// </summary>
public static class L2EffectMeshUe2Props
{
    const string Package = "LineageEffectsTextures";
    const string BareTextureIndexRelative = "Data/Meta/Materials/effect-mesh-bare-texture-shader.tsv";

    static Dictionary<string, string> _bareTextureToShader;
    static bool _bareLoaded;

    public static bool TryEvaluatePrimaryMaterial(
        string materialClass,
        string materialPath,
        out L2Ue2MaterialChain.Eval eval)
    {
        eval = null;
        if (string.IsNullOrEmpty(materialClass) || string.IsNullOrEmpty(materialPath))
        {
            return false;
        }

        L2TwoSidedMaterials.EnsureLoaded();
        string shaderMaterialName = null;
        if (string.Equals(materialClass, "Shader", StringComparison.OrdinalIgnoreCase))
        {
            if (!L2EffectImportUtil.TryParseRef(materialPath, out _, out shaderMaterialName) ||
                string.IsNullOrEmpty(shaderMaterialName))
            {
                return false;
            }
        }
        else if (string.Equals(materialClass, "Texture", StringComparison.OrdinalIgnoreCase))
        {
            if (!L2EffectImportUtil.TryParseRef(materialPath, out _, out string textureName) ||
                string.IsNullOrEmpty(textureName) ||
                !TryBareTextureShaderAlias(textureName, out shaderMaterialName))
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        if (!L2TwoSidedMaterials.TryGetPackageChainProps(Package, shaderMaterialName, out var chainProps))
        {
            return false;
        }

        eval = L2Ue2MaterialChain.Evaluate(Package, shaderMaterialName, chainProps);
        if (eval.Errors.Count > 0)
        {
            Debug.LogWarning(
                "[L2EffectGenerator] mesh UE2 chain " + Package + "." + shaderMaterialName + ": " +
                string.Join("; ", eval.Errors));
            eval = null;
            return false;
        }

        return true;
    }

    public static void ApplyEvalToBinding(L2Ue2MaterialChain.Eval eval, L2EffectMeshPackageBinding binding)
    {
        if (eval == null || binding == null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(eval.EnvTexture))
        {
            binding.SpecularEnvTextureName = L2Ue2MaterialChain.ShortName(eval.EnvTexture);
            binding.SpecularEnvMapType = eval.EnvMapType;
            binding.ModulateSpecular2X = eval.ModulateSpecular2X;
            binding.HasSpecularEnv = true;
        }

        if (!string.IsNullOrEmpty(eval.SelfIllumEnvTexture))
        {
            binding.SelfIllumEnvTextureName = L2Ue2MaterialChain.ShortName(eval.SelfIllumEnvTexture);
            binding.SelfIllumEnvMapType = eval.SelfIllumEnvMapType;
            binding.HasSelfIllumEnv = true;
        }
    }

    static bool TryBareTextureShaderAlias(string textureShortName, out string shaderMaterialName)
    {
        EnsureBareTextureIndex();
        return _bareTextureToShader.TryGetValue(textureShortName, out shaderMaterialName);
    }

    static void EnsureBareTextureIndex()
    {
        if (_bareLoaded)
        {
            return;
        }

        _bareLoaded = true;
        _bareTextureToShader = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string path = Path.Combine(Application.streamingAssetsPath, BareTextureIndexRelative);
        if (!File.Exists(path))
        {
            return;
        }

        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            string[] cells = line.Split('\t');
            if (cells.Length < 2 || cells[0].Length == 0 || cells[1].Length == 0)
            {
                continue;
            }

            _bareTextureToShader[cells[0].Trim()] = cells[1].Trim();
        }
    }
}
#endif