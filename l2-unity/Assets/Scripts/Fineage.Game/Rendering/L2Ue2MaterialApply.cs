using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Writes one <see cref="L2Ue2MaterialChain.Eval"/> onto a material.
/// Time-varying TexPanner / TexOscillator offsets go through <see cref="ApplyUv"/>.
/// </summary>
public static class L2Ue2MaterialApply
{
    /// <summary>The one leaf shader. Bark is L2/World/TreeModulate2X, deco grass Shader Graphs/L2Grass.</summary>
    public const string TreeLeafShaderName = "L2/World/TreeLeafModulate2X";

    /// <summary>UE2 deco grass on TerrainInfo DecoLayers (shader-graph wind path).</summary>
    public const string GrassShaderName = "Shader Graphs/L2Grass";

    /// <summary>
    /// Properties a bound shader may use as the D3D9 AlphaRef. Apply writes the same
    /// AlphaRef/255 to every one the material exposes, so the clip, the mip coverage
    /// reference and the props cannot drift. <c>_AlphaClip</c> is the 0/1 toggle, not a threshold.
    /// </summary>
    static readonly string[] AlphaClipThresholdProperties =
    {
        "_Cutoff",             // L2TreeLeafModulate2X, URP Lit
        "_AlphaThreshold",     // L2Grass
        "_AlphaClipThreshold", // leftover URP / SpeedTree name
    };
    // UE2 TreatAsTwoSided on the tree family. Named with the L2 prefix on purpose: plain
    // `_TwoSided` is URP SpeedTree8's cull enum, which is a different flag.
    public const string TreatAsTwoSidedProperty = "_L2TreatAsTwoSided";

    /// <summary>True when the resolved D3D9 blend state is anything but One/Zero.</summary>
    public static bool IsBlended(L2Ue2MaterialChain.Eval eval) => eval.SrcBlend != 1 || eval.DstBlend != 0;

    /// <summary>
    /// The one queue rule. It follows the real D3D9 state of the material, not its shader
    /// family: a blended material sorts back to front (Transparent); an alpha-tested material
    /// that does not blend is an opaque cutout, drawn front to back in AlphaTest and writing
    /// depth; everything else is plain opaque Geometry. ZWrite is not part of this choice.
    /// </summary>
    public static int RenderQueueFor(L2Ue2MaterialChain.Eval eval)
    {
        if (IsBlended(eval))
            return (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return eval.AlphaTest
            ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest
            : (int)UnityEngine.Rendering.RenderQueue.Geometry;
    }

    public static string RenderTypeFor(L2Ue2MaterialChain.Eval eval)
    {
        if (IsBlended(eval))
            return "Transparent";
        return eval.AlphaTest ? "TransparentCutout" : "Opaque";
    }

    public static void Apply(Material material, L2Ue2MaterialChain.Eval eval, float time, Func<string, Texture> textures, string propsPackage)
    {
        if (material == null || eval == null)
            return;
        if (string.IsNullOrEmpty(propsPackage))
            throw new InvalidDataException("[Ue2Material] material " + eval.MaterialName + " Apply missing propsPackage");
        if (TryApplyFlameAdd(material, eval, textures, propsPackage))
            return;
        bool chain = L2Ue2MaterialChain.NeedsChainShader(eval);
        if (chain && (material.shader == null || material.shader.name != L2Ue2MaterialChain.ChainShaderName))
        {
            Shader shader = Shader.Find(L2Ue2MaterialChain.ChainShaderName);
            if (shader == null)
            {
                Debug.LogError("[Ue2Material] material " + eval.MaterialName + " op Shader shader " +
                               L2Ue2MaterialChain.ChainShaderName + " missing");
            }
            else
            {
                material.shader = shader;
            }
        }
        else if (!chain)
            ApplyWorldShaderForRole(material, eval, propsPackage);

        SetTex(material, eval, "_BaseMap", eval.DiffuseTexture, textures);
        SetTex(material, eval, "_MainTex", eval.DiffuseTexture, textures);
        if (chain || material.HasProperty("_OpacityMap"))
            SetTex(material, eval, "_OpacityMap", eval.OpacityTexture, textures);
        SetTex(material, eval, "_SpecularMap", eval.SpecularTexture, textures);
        SetTex(material, eval, "_SpecMask", eval.SpecularityMaskTexture, textures);
        SetTex(material, eval, "_EmissionMap", eval.SelfIlluminationTexture, textures);
        SetTex(material, eval, "_EmissionMask", eval.SelfIlluminationMaskTexture, textures);
        SetTex(material, eval, "_DetailMap", eval.DetailTexture, textures);
        SetTex(material, eval, "_EnvMap", eval.EnvTexture, textures);
        SetTex(material, eval, "_CombineMap", eval.CombineTexture, textures);
        SetTex(material, eval, "_CombineMask", eval.CombineMaskTexture, textures);

        SetFloat(material, "_CombineOp", eval.CombineOp);
        SetFloat(material, "_AlphaOp", eval.AlphaOp);
        SetFloat(material, "_EnvMapType", eval.EnvMapType);
        SetFloat(material, "_HasOpacity", string.IsNullOrEmpty(eval.OpacityTexture) ? 0f : 1f);
        SetFloat(material, "_HasSpec", string.IsNullOrEmpty(eval.SpecularTexture) ? 0f : 1f);
        SetFloat(material, "_HasSpecMask", string.IsNullOrEmpty(eval.SpecularityMaskTexture) ? 0f : 1f);
        SetFloat(material, "_HasEmit", string.IsNullOrEmpty(eval.SelfIlluminationTexture) ? 0f : 1f);
        SetFloat(material, "_HasEmitMask", string.IsNullOrEmpty(eval.SelfIlluminationMaskTexture) ? 0f : 1f);
        SetFloat(material, "_HasDetail", string.IsNullOrEmpty(eval.DetailTexture) ? 0f : 1f);
        SetFloat(material, "_HasEnv", string.IsNullOrEmpty(eval.EnvTexture) ? 0f : 1f);
        SetFloat(material, "_HasCombine", eval.CombineOp >= 0 ? 1f : 0f);
        bool hasCombineMask = !string.IsNullOrEmpty(eval.CombineMaskTexture) || eval.CombineMaskUsesVertexColor;
        SetFloat(material, "_HasCombineMask", hasCombineMask ? 1f : 0f);
        SetFloat(material, "_CombineMaskVertexColor", eval.CombineMaskUsesVertexColor ? 1f : 0f);
        float combineScale = eval.CombineModulate4X ? 4f : eval.CombineModulate2X ? 2f : 1f;
        SetFloat(material, "_CombineModulateScale", combineScale);
        SetFloat(material, "_CombineInvertMask", eval.CombineInvertMask ? 1f : 0f);
        bool combineColor = eval.CombineMaterial2 == L2Ue2MaterialChain.CombineMaterial2Kind.FadeColor;
        SetFloat(material, "_HasCombineMaterial2Color", combineColor ? 1f : 0f);
        if (combineColor)
        {
            Color c = L2Ue2MaterialChain.SampleFadeColor(
                eval.CombineFadeColor1, eval.CombineFadeColor2, eval.CombineFadePeriod,
                eval.CombineFadePhase, eval.CombineFadeType, time);
            SetColor(material, "_CombineMaterial2Color", c);
        }
        SetFloat(material, "_DetailScale", eval.DetailScale <= 0f ? 1f : eval.DetailScale);
        SetFloat(material, "_Modulate2X", eval.ModulateStaticLighting2X ? 1f : 0f);
        SetFloat(material, "_ModulateSpecular2X", eval.ModulateSpecular2X ? 1f : 0f);
        SetFloat(material, "_LightSpecular", eval.PerformLightingOnSpecularPass ? 1f : 0f);
        SetFloat(material, "_AlphaClip", eval.AlphaTest ? 1f : 0f);
        if (eval.AlphaTest)
            material.EnableKeyword("_ALPHATEST_ON");
        else
            material.DisableKeyword("_ALPHATEST_ON");
        if (eval.AlphaTest)
        {
            // D3D9 AlphaFunc GREATER AlphaRef. One value, written onto every clip
            // property this shader exposes (_Cutoff on the leaf shader, _AlphaThreshold on
            // L2Grass), and the importer preserves mip coverage against the same byte.
            float cutoff = eval.HasAlphaRef ? eval.AlphaRef / 255f : 0f;
            ApplyAlphaClipThreshold(material, cutoff, eval.MaterialName);
            if (!eval.HasAlphaRef)
                Debug.LogError("[Ue2Material] material " + eval.MaterialName + " op Shader property AlphaRef missing");
        }
        else if (IsBlended(eval) && material.HasProperty("_Cutoff"))
        {
            // No D3D9 AlphaTest: the leaf shader clips with _Cutoff, so a stale serialized
            // cutout threshold (0.5 on imported URP Lit) would cut the soft Opacity edges of a
            // blended fern. Only alpha 0 is discarded (clip(a - 1e-5)).
            material.SetFloat("_Cutoff", 0f);
        }
        // Cull comes only from Shader.TwoSided (true = Cull Off).
        L2TwoSidedMaterials.Apply(material, eval.TwoSided, eval.MaterialName);
        // ZWrite always comes from the evaluator (UE2 default true when the dump has no
        // ZWrite). Written unconditionally on purpose: a stale serialized _ZWrite in a .mat
        // must not survive a rebuild, otherwise build and runtime disagree on one material.
        SetFloat(material, "_ZWrite", eval.ZWrite ? 1f : 0f);
        // TreatAsTwoSided is the lighting flag, never the cull mode: the leaf shader flips
        // the shading normal on backfaces. It only exists on the tree family.
        if (material.HasProperty(TreatAsTwoSidedProperty))
            SetFloat(material, TreatAsTwoSidedProperty, eval.TreatAsTwoSided ? 1f : 0f);
        SetFloat(material, "_SrcBlend", eval.SrcBlend);
        SetFloat(material, "_DstBlend", eval.DstBlend);

        material.SetOverrideTag("RenderType", RenderTypeFor(eval));
        material.renderQueue = RenderQueueFor(eval);

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", eval.HasColor ? eval.Color : Color.white);
        L2StaticMeshSwayMaterialMetadata.ApplySwaySpeed(material, propsPackage, eval.MaterialName);
        ApplyUv(material, eval, time);
    }

    public static void ApplyUv(Material material, L2Ue2MaterialChain.Eval eval, float time)
    {
        if (material == null || eval == null)
            return;
        SetSt(material, "_BaseMap", eval.DiffuseUv, time);
        SetSt(material, "_MainTex", eval.DiffuseUv, time);
        SetSt(material, "_OpacityMap", eval.OpacityUv, time);
        SetSt(material, "_SpecularMap", eval.SpecularUv, time);
        SetSt(material, "_EmissionMap", eval.SelfIllumUv, time);
        SetSt(material, "_EnvMap", eval.SpecularUv, time);
        SetSt(material, "_CombineMap", eval.CombineUv, time);
    }

    /// <summary>
    /// UE2 props-own .utx folder for index lookups. <paramref name="materialContext"/> is usually the
    /// shader stem, but brush bake and chain evaluation pass <c>package.shader</c>; nested imports such
    /// as <c>Texture'Shine.azit_A_flag003'</c> live under <c>azit_a_t</c>, not a <c>Shine</c> folder.
    /// </summary>
    static string PropsOwnUtxFromMaterialContext(string materialContext)
    {
        if (string.IsNullOrEmpty(materialContext))
            return materialContext;
        string fromQualified = L2Ue2MaterialChain.PackageName(materialContext);
        return !string.IsNullOrEmpty(fromQualified) ? fromQualified : materialContext;
    }

    public static string PickTexturePath(IReadOnlyList<string> names, IReadOnlyList<string> packages, IReadOnlyList<string> paths, string reference, List<string> errors, string material)
    {
        if (string.IsNullOrEmpty(reference) || names == null)
            return null;
        string package = L2Ue2MaterialChain.PackageName(reference);
        string shortName = L2Ue2MaterialChain.ShortName(reference);
        string propsOwnUtx = PropsOwnUtxFromMaterialContext(material);
        // Dedup by path: ue2-texture-index.tsv often lists the same asset twice.
        var uniquePaths = new List<string>();
        var uniquePackages = new List<string>();
        int count = Math.Min(names.Count, Math.Min(packages.Count, paths.Count));
        for (int i = 0; i < count; i++)
        {
            if (!string.Equals(names[i], shortName, StringComparison.OrdinalIgnoreCase))
                continue;
            string path = paths[i];
            bool seen = false;
            for (int u = 0; u < uniquePaths.Count; u++)
            {
                if (string.Equals(uniquePaths[u], path, StringComparison.OrdinalIgnoreCase))
                {
                    seen = true;
                    break;
                }
            }
            if (seen)
                continue;
            uniquePaths.Add(path);
            uniquePackages.Add(packages[i]);
        }
        if (uniquePaths.Count == 0)
        {
            errors?.Add("[Ue2Material] material " + material + " texture " + reference + " missing");
            return null;
        }
        if (package != null)
        {
            var packagedPaths = new List<string>();
            for (int i = 0; i < uniquePaths.Count; i++)
            {
                if (!string.Equals(uniquePackages[i], package, StringComparison.OrdinalIgnoreCase))
                    continue;
                packagedPaths.Add(uniquePaths[i]);
            }
            string group = L2Ue2MaterialChain.GroupSegment(reference);
            if (!string.IsNullOrEmpty(group) && packagedPaths.Count >= 1)
            {
                var grouped = new List<string>();
                for (int i = 0; i < packagedPaths.Count; i++)
                {
                    string path = packagedPaths[i].Replace('\\', '/');
                    if (path.IndexOf("/" + group + "/", StringComparison.OrdinalIgnoreCase) >= 0
                        || path.EndsWith("/" + group, StringComparison.OrdinalIgnoreCase))
                        grouped.Add(packagedPaths[i]);
                }
                if (grouped.Count == 1)
                    return grouped[0];
                if (grouped.Count > 1)
                {
                    errors?.Add("[Ue2Material] material " + material + " texture " + reference + " ambiguous");
                    return null;
                }
                // Inner UE2 Package inside one .utx (e.g. execution_tx under dion_punish_t.utx): imports flatten
                // to Data/Textures/<pkg>/<stem>.png with no /execution_tx/ path segment.
                if (grouped.Count == 0
                    && packagedPaths.Count == 1
                    && !string.IsNullOrEmpty(material)
                    && string.Equals(package, material, StringComparison.OrdinalIgnoreCase))
                    return packagedPaths[0];
            }
            if (packagedPaths.Count == 1)
                return packagedPaths[0];
            if (packagedPaths.Count > 1)
            {
                errors?.Add("[Ue2Material] material " + material + " texture " + reference + " ambiguous");
                return null;
            }
            // Nested UE2 import package (e.g. Texture'aden.nationalC_cross2' inside aden_memorial_t.utx):
            // the texture object lives in the props-own .utx, not a separate aden.utx on disk.
            if (packagedPaths.Count == 0
                && !string.IsNullOrEmpty(propsOwnUtx)
                && !string.Equals(package, propsOwnUtx, StringComparison.OrdinalIgnoreCase))
            {
                var ownUtxPaths = new List<string>();
                for (int i = 0; i < uniquePaths.Count; i++)
                {
                    if (!string.Equals(uniquePackages[i], propsOwnUtx, StringComparison.OrdinalIgnoreCase))
                        continue;
                    ownUtxPaths.Add(uniquePaths[i]);
                }
                if (ownUtxPaths.Count == 1)
                    return ownUtxPaths[0];
                if (ownUtxPaths.Count > 1)
                {
                    errors?.Add("[Ue2Material] material " + material + " texture " + reference + " ambiguous");
                    return null;
                }
            }
        }
        if (uniquePaths.Count == 1)
            return uniquePaths[0];
        // Bare Texture'Name' references resolve inside the material's own .utx (retail: props-own package).
        if (uniquePaths.Count > 1 && !string.IsNullOrEmpty(propsOwnUtx))
        {
            var scoped = new List<string>();
            for (int i = 0; i < uniquePaths.Count; i++)
            {
                if (!string.Equals(uniquePackages[i], propsOwnUtx, StringComparison.OrdinalIgnoreCase))
                    continue;
                scoped.Add(uniquePaths[i]);
            }
            if (scoped.Count == 1)
                return scoped[0];
        }
        errors?.Add("[Ue2Material] material " + material + " texture " + reference + " ambiguous");
        return null;
    }

    /// <summary>
    /// A material that already shows a texture from one package must not take a diffuse
    /// from another package. An empty current texture, or a texture the index does not
    /// know, does not contradict the props.
    /// </summary>
    public static bool TexturePackageAgrees(
        string currentTexture,
        string diffuseReference,
        IReadOnlyList<string> names,
        IReadOnlyList<string> packages,
        out string detail)
    {
        detail = null;
        if (string.IsNullOrEmpty(currentTexture) || string.IsNullOrEmpty(diffuseReference))
            return true;

        string currentShort = L2Ue2MaterialChain.ShortName(currentTexture);
        string diffuseShort = L2Ue2MaterialChain.ShortName(diffuseReference);
        if (string.Equals(currentShort, diffuseShort, StringComparison.OrdinalIgnoreCase))
            return true;

        string currentPackage = UniquePackage(names, packages, currentShort);
        string diffusePackage = L2Ue2MaterialChain.PackageName(diffuseReference);
        if (string.IsNullOrEmpty(diffusePackage))
            diffusePackage = UniquePackage(names, packages, diffuseShort);
        if (string.IsNullOrEmpty(currentPackage) || string.IsNullOrEmpty(diffusePackage))
            return true;
        if (string.Equals(currentPackage, diffusePackage, StringComparison.OrdinalIgnoreCase))
            return true;

        detail = "texture " + currentTexture + " package " + currentPackage
            + " vs props diffuse " + diffuseReference + " package " + diffusePackage;
        return false;
    }

    static string UniquePackage(IReadOnlyList<string> names, IReadOnlyList<string> packages, string shortName)
    {
        if (names == null || packages == null || string.IsNullOrEmpty(shortName))
            return null;
        string found = null;
        int count = Math.Min(names.Count, packages.Count);
        for (int i = 0; i < count; i++)
        {
            if (!string.Equals(names[i], shortName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (found == null)
                found = packages[i];
            else if (!string.Equals(found, packages[i], StringComparison.OrdinalIgnoreCase))
                return null;
        }
        return found;
    }

    public static void LoadIndex(string tsv, List<string> names, List<string> packages, List<string> paths)
    {
        if (!File.Exists(tsv))
        {
            Debug.LogError("[Ue2Material] texture index missing " + tsv);
            return;
        }
        string[] lines = File.ReadAllLines(tsv);
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == 0 && lines[i].StartsWith("name\t", StringComparison.Ordinal))
                continue;
            string[] cells = lines[i].Split('\t');
            if (cells.Length < 3 || cells[0].Length == 0)
                continue;
            names.Add(cells[0]);
            packages.Add(cells[1]);
            paths.Add(cells[2]);
        }
    }

    /// <summary>
    /// World role from <paramref name="propsPackage"/> + eval picks TreeLeaf vs StaticMeshModulate2X.
    /// L2Grass deco (#2355) is left on the graph shader assigned by the deco import path.
    /// </summary>
    public static void ApplyWorldShaderForRole(Material material, L2Ue2MaterialChain.Eval eval, string propsPackage)
    {
        if (material == null || eval == null)
            return;
        // Bark stays on TreeModulate2X; bare texture rows in the role index are static_mesh.
        if (eval.IsBareTexture && material.shader != null && material.shader.name == "L2/World/TreeModulate2X")
            return;

        if (!L2StaticMeshMaterialRole.TryGetRole(propsPackage, eval.MaterialName, out string role))
        {
            Debug.LogError("[Ue2Material] material " + propsPackage + "." + eval.MaterialName
                + " has no row in " + L2StaticMeshMaterialRole.IndexRelative);
            return;
        }
        if (role == L2StaticMeshMaterialRole.RoleActor)
            return;

        if (role == L2StaticMeshMaterialRole.RoleDecoGrass)
        {
            Shader grass = Shader.Find(GrassShaderName);
            if (grass == null)
                throw new InvalidDataException("[Ue2Material] material " + eval.MaterialName + " shader " + GrassShaderName + " missing");
            material.shader = grass;
        }
        else if (role == L2StaticMeshMaterialRole.RoleTreeLeaf)
        {
            Shader leaf = Shader.Find(TreeLeafShaderName);
            if (leaf == null)
                throw new InvalidDataException("[Ue2Material] material " + eval.MaterialName + " shader " + TreeLeafShaderName + " missing");
            material.shader = leaf;
        }
        else if (role == L2StaticMeshMaterialRole.RoleFlameAdd)
        {
            Shader flame = Shader.Find(L2StaticMeshMaterialRole.FlameAddShaderName);
            if (flame == null)
                throw new InvalidDataException("[Ue2Material] material " + eval.MaterialName + " shader "
                    + L2StaticMeshMaterialRole.FlameAddShaderName + " missing");
            material.shader = flame;
        }
        else if (role == L2StaticMeshMaterialRole.RoleStaticMesh)
        {
            Shader sm = Shader.Find(L2StaticMeshMaterialRole.StaticMeshShaderName);
            if (sm == null)
                throw new InvalidDataException("[Ue2Material] material " + eval.MaterialName + " shader "
                    + L2StaticMeshMaterialRole.StaticMeshShaderName + " missing");
            material.shader = sm;
        }
    }

    /// <summary>
    /// Brazier flame cards: unlit One-One additive with billboard collapse in <see cref="L2StaticMeshMaterialRole.FlameAddShaderName"/>.
    /// Skips Ue2Chain so <c>OB_Brighten</c> + <c>ModulateStaticLighting2X</c> do not blow the cross mesh out white.
    /// </summary>
    static bool TryApplyFlameAdd(
        Material material,
        L2Ue2MaterialChain.Eval eval,
        Func<string, Texture> textures,
        string propsPackage)
    {
        if (!L2StaticMeshMaterialRole.TryGetRole(propsPackage, eval.MaterialName, out string role)
            || role != L2StaticMeshMaterialRole.RoleFlameAdd)
            return false;

        Shader flame = Shader.Find(L2StaticMeshMaterialRole.FlameAddShaderName);
        if (flame == null)
        {
            Debug.LogError("[Ue2Material] material " + eval.MaterialName + " shader "
                + L2StaticMeshMaterialRole.FlameAddShaderName + " missing");
            return false;
        }

        material.shader = flame;
        SetTex(material, eval, "_BaseMap", eval.DiffuseTexture, textures);
        SetTex(material, eval, "_MainTex", eval.DiffuseTexture, textures);
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", eval.HasColor ? eval.Color : Color.white);
        L2TwoSidedMaterials.Apply(material, eval.TwoSided, eval.MaterialName);
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return true;
    }

    public static string RequirePropsPackage(Material material, string shaderMaterialName) =>
        L2TwoSidedMaterials.RequirePropsPackage(material, shaderMaterialName);

    public static bool IsLeafShader(Shader shader)
    {
        if (shader == null)
            return false;
        return shader.name == TreeLeafShaderName;
    }

    public static bool IsGrassShader(Shader shader)
    {
        if (shader == null)
            return false;
        return shader.name == GrassShaderName;
    }

    /// <summary>
    /// True when a material&apos;s committed Unity state is alpha-tested cutout: the
    /// <c>_ALPHATEST_ON</c> keyword and <c>_AlphaClip</c> toggle written together by
    /// <see cref="Apply"/>. Runtime and editor code must probe cutout through this helper,
    /// not inline <c>GetFloat(&quot;_AlphaClip&quot;)</c> (duplicate-paths §3, #2042).
    /// </summary>
    public static bool MaterialHasCommittedAlphaTest(Material material)
    {
        if (material == null)
            return false;
        return material.IsKeywordEnabled("_ALPHATEST_ON")
            && material.HasProperty("_AlphaClip")
            && material.GetFloat("_AlphaClip") > 0.5f;
    }

    /// <summary>The 0..1 clip threshold the bound shader actually tests, or false if it has none.</summary>
    public static bool TryGetAlphaClipThreshold(Material material, out float threshold)
    {
        threshold = 0f;
        if (material == null)
            return false;
        string shader = material.shader != null ? material.shader.name : "";
        if (shader == TreeLeafShaderName && material.HasProperty("_Cutoff"))
        {
            threshold = material.GetFloat("_Cutoff");
            return true;
        }
        for (int i = 0; i < AlphaClipThresholdProperties.Length; i++)
        {
            string name = AlphaClipThresholdProperties[i];
            if (!material.HasProperty(name))
                continue;
            threshold = material.GetFloat(name);
            return true;
        }
        return false;
    }

    /// <summary>Writes AlphaRef/255 onto every clip-threshold property the material exposes.</summary>
    public static void ApplyAlphaClipThreshold(Material material, float cutoff, string materialName)
    {
        bool wrote = false;
        for (int i = 0; i < AlphaClipThresholdProperties.Length; i++)
        {
            string name = AlphaClipThresholdProperties[i];
            if (!material.HasProperty(name))
                continue;
            material.SetFloat(name, cutoff);
            wrote = true;
        }
        if (!wrote)
        {
            string shader = material.shader != null ? material.shader.name : "<null>";
            Debug.LogError("[Ue2Material] material " + materialName + " shader \"" + shader
                + "\" has AlphaTest but no clip-threshold property (_Cutoff/_AlphaThreshold/_AlphaClipThreshold)");
        }
    }

    static void SetTex(Material material, L2Ue2MaterialChain.Eval eval, string prop, string reference, Func<string, Texture> textures)
    {
        if (string.IsNullOrEmpty(reference) || textures == null || !material.HasProperty(prop))
            return;
        Texture tex = textures(reference);
        if (tex == null)
            return;
        material.SetTexture(prop, tex);
    }

    static void SetFloat(Material material, string prop, float value)
    {
        if (material.HasProperty(prop))
            material.SetFloat(prop, value);
    }

    static void SetColor(Material material, string prop, Color value)
    {
        if (material.HasProperty(prop))
            material.SetColor(prop, value);
    }

    static void SetSt(Material material, string textureProp, L2Ue2MaterialChain.UvMod uv, float time)
    {
        if (!material.HasProperty(textureProp))
            return;
        L2Ue2MaterialChain.UvSample sample = L2Ue2MaterialChain.SampleUv(uv, time);
        material.SetTextureScale(textureProp, new Vector2(sample.ScaleU, sample.ScaleV));
        material.SetTextureOffset(textureProp, new Vector2(sample.OffsetU, sample.OffsetV));
    }
}
