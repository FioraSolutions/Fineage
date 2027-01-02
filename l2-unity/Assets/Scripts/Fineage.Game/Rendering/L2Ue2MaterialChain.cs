using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// One UE2 material path. Walks the committed <c>*.props.txt</c> chain
/// (Shader slots, Combiner, TexCoordSource, VertexColor, FinalBlend, TexPanner, TexOscillator, TexEnvMap, TexScaler)
/// and produces the parameters <see cref="L2Ue2MaterialApply"/> writes.
/// A referenced op with no props, or a property this path does not execute, is an error
/// naming the material and the op. No per-mesh rates.
/// </summary>
public static class L2Ue2MaterialChain
{
    public const string ChainShaderName = "L2/World/Ue2Chain";

    public enum MaterialOperandKind
    {
        Unresolved = 0,
        Texture,
        FadeColor,
        Combiner,
        VertexColor,
    }

    public enum CombineMaterial2Kind
    {
        None = 0,
        Texture,
        FadeColor,
    }

    public struct UvMod
    {
        public float ScaleU;
        public float ScaleV;
        public float OffsetU;
        public float OffsetV;
        public float PanU;
        public float PanV;
        public bool Oscillate;
        public int OscUType;
        public int OscVType;
        public float OscURate;
        public float OscVRate;
        public float OscUPhase;
        public float OscVPhase;
        public float OscUAmp;
        public float OscVAmp;
        public float OscUOffset;
        public float OscVOffset;
        /// <summary>Constant UV rotation in turns (UE2 rotator yaw / 65536).</summary>
        public float RotTurns;

        public static UvMod Identity => new UvMod { ScaleU = 1f, ScaleV = 1f };
    }

    public struct UvSample
    {
        public float ScaleU;
        public float ScaleV;
        public float OffsetU;
        public float OffsetV;
    }

    public sealed class Eval
    {
        public string MaterialName;
        public string Op;
        public string DiffuseTexture;
        public int DiffuseUSize;
        public int DiffuseVSize;
        public string OpacityTexture;
        public string SpecularTexture;
        public string SpecularityMaskTexture;
        public string SelfIlluminationTexture;
        public string SelfIlluminationMaskTexture;
        public string DetailTexture;
        public float DetailScale = 1f;
        public string EnvTexture;
        public int EnvMapType = -1;
        public string SelfIllumEnvTexture;
        public int SelfIllumEnvMapType = -1;
        public int CombineOp = -1;
        public int AlphaOp = -1;
        public string CombineTexture;
        public string CombineMaskTexture;
        /// <summary>Combiner <c>Mask = VertexColor'…'</c> — alpha comes from mesh COLOR, not a texture.</summary>
        public bool CombineMaskUsesVertexColor;
        public bool CombineInvertMask;
        public bool CombineModulate2X;
        public bool CombineModulate4X;
        public bool HasCombineMaterial2Fade;
        public CombineMaterial2Kind CombineMaterial2;
        public Color CombineFadeColor1 = Color.white;
        public Color CombineFadeColor2 = Color.white;
        public float CombineFadePeriod = 1f;
        public float CombineFadePhase;
        public int CombineFadeType;
        public UvMod DiffuseUv = UvMod.Identity;
        public UvMod OpacityUv = UvMod.Identity;
        public UvMod SpecularUv = UvMod.Identity;
        public UvMod SelfIllumUv = UvMod.Identity;
        public UvMod CombineUv = UvMod.Identity;
        public bool AlphaTest;
        public bool HasAlphaRef;
        public int AlphaRef;
        // Shader.TwoSided is the rasterizer cull state: true = Cull Off, false = Cull Back.
        public bool TwoSided;
        // Shader.TreatAsTwoSided is a LIGHTING flag only (light the far side of a quad with
        // the camera-facing normal). It never changes cull. They are separate properties in
        // the original and stay separate here.
        public bool TreatAsTwoSided;
        public bool HasZWrite;
        public bool ZWrite = true;
        public string OutputBlending;
        public string FrameBufferBlending;
        public bool ModulateStaticLighting2X = true;
        public bool ModulateSpecular2X;
        public bool PerformLightingOnSpecularPass;
        public int SrcBlend = 1;
        public int DstBlend = 0;
        public bool HasColorModifier;
        public bool HasColor;
        public Color Color = Color.white;
        public readonly List<string> Errors = new List<string>();
        /// <summary>UTexture without a Shader object (bark, stumps); <see cref="BareTexture"/>.</summary>
        public bool IsBareTexture;
    }

    static readonly Regex LineRe = new Regex(
        @"^\s*([A-Za-z_][A-Za-z0-9_]*(?:\[\d+\])?)\s*=\s*(.*?)\s*$",
        RegexOptions.Compiled);

    static readonly Regex ObjRefRe = new Regex(
        @"^([A-Za-z_][A-Za-z0-9_]*)'([^']+)'$",
        RegexOptions.Compiled);

    static readonly Regex EnumRe = new Regex(
        @"^([A-Za-z_][A-Za-z0-9_]*)\s*\(\s*(-?\d+)\s*\)$",
        RegexOptions.Compiled);

    static readonly HashSet<string> KnownOps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Texture", "Shader", "Combiner", "TexCoordSource", "VertexColor", "FinalBlend", "ColorModifier", "FadeColor",
        "TexPanner", "TexPannerTriggered", "TexOscillator", "TexOscillatorTriggered", "TexEnvMap", "TexScaler",
        "TexRotator", "Cubemap",
    };

    static readonly HashSet<string> ShaderProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Diffuse", "NormalMap", "Opacity", "Specular", "SpecularityMask", "SelfIllumination",
        "SelfIlluminationMask", "Detail", "DetailScale", "OutputBlending", "TwoSided", "Wireframe",
        "ModulateStaticLighting2X", "PerformLightingOnSpecularPass", "ModulateSpecular2X",
        "TreatAsTwoSided", "ZWrite", "AlphaTest", "AlphaRef", "Opacity_Bio", "HeightMap",
        "SpecularMask", "GlossinessMask", "ReflectionMask", "EmissiveMask", "SubsurfaceMask",
        "ClipMask", "FallbackMaterial", "DefaultMaterial", "SurfaceType", "bUseTextureAsHeat",
        "HeatMaterial",
    };

    static readonly HashSet<string> CombinerProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "CombineOperation", "AlphaOperation", "Material1", "Material2", "Mask", "InvertMask", "Modulate2X", "Modulate4X",
    };

    static readonly HashSet<string> TexCoordSourceProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Material", "SourceChannel",
    };

    static readonly HashSet<string> VertexColorProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "FallbackMaterial", "DefaultMaterial", "SurfaceType", "bUseTextureAsHeat", "HeatMaterial",
    };

    static readonly HashSet<string> FadeColorProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Color1", "Color2", "FadePeriod", "FadePhase", "ColorFadeType", "FallbackMaterial", "DefaultMaterial",
        "SurfaceType", "bUseTextureAsHeat", "HeatMaterial",
    };

    static readonly HashSet<string> FinalBlendProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "FrameBufferBlending", "ZWrite", "ZTest", "AlphaTest", "TwoSided", "AlphaRef", "Material",
    };

    static readonly HashSet<string> ColorModifierProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Color", "RenderTwoSided", "AlphaBlend", "Material",
    };

    /// <summary>
    /// TexModifier fields shared by TexPanner, TexOscillator, TexScaler and TexRotator
    /// (Engine.u: <c>ETexCoordSource</c>, <c>ETexCoordCount</c>, <c>bool TexCoordProjected</c>).
    /// A lossless dump writes them on every TexModifier, so the chain reads them from one place;
    /// see <see cref="ReadTexModifier"/> for the values the renderer does not execute.
    /// </summary>
    static readonly HashSet<string> TexModifierProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "TexCoordSource", "TexCoordCount", "TexCoordProjected",
    };

    static readonly HashSet<string> PannerProps = new HashSet<string>(StringComparer.Ordinal)
    {
            "Material", "PanDirection", "PanRate", "USize", "VSize", "UClamp", "VClamp",
    };

    static readonly HashSet<string> OscProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Material", "UOscillationRate", "VOscillationRate", "UOscillationPhase", "VOscillationPhase",
        "UOscillationAmplitude", "VOscillationAmplitude", "UOscillationType", "VOscillationType",
        "UOffset", "VOffset", "StopAfterPeriod",
    };

    static readonly HashSet<string> EnvProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Material", "EnvMapType",
    };

    static readonly HashSet<string> ScalerProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Material", "UScale", "VScale", "UOffset", "VOffset",
        "TexCoordSource", "TexCoordCount", "TexCoordProjected",
    };

    static readonly HashSet<string> RotatorProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "Material", "Rotation", "TexRotationType", "ConstantRotation",
        "UOffset", "VOffset", "OscillationRate", "OscillationAmplitude", "OscillationPhase",
    };

    /// <summary>
    /// A UE2 UTexture drawn directly on a mesh (no Shader object, so no props): one-sided,
    /// opaque, writes depth, no alpha test. Bark and stumps are this; the D3D9 state goes
    /// through the same <see cref="L2Ue2MaterialApply.Apply"/> as any Shader.
    /// </summary>
    public static Eval BareTexture(string materialName)
    {
        return new Eval { MaterialName = materialName ?? "", HasZWrite = true, ZWrite = true, IsBareTexture = true };
    }

    /// <summary>
    /// UE2 UTexture on a static-mesh role row (no Shader props). Retail <c>bMasked</c> textures use
    /// D3D9 masked blending with AlphaRef 0x7F, same as <see cref="BareTexture"/> otherwise (#2605).
    /// </summary>
    public static Eval BareCommittedWorldTexture(string materialName)
        => BareCommittedWorldTexture(null, materialName);

    /// <summary>
    /// Same as <see cref="BareCommittedWorldTexture(string)"/> with retail package for
    /// <see cref="L2Ue2PlainTextureFlags"/> lookup (#3538 / #2605).
    /// </summary>
    public static Eval BareCommittedWorldTexture(string package, string materialName)
    {
        if (!string.IsNullOrEmpty(package) && !string.IsNullOrEmpty(materialName)
            && L2TwoSidedMaterials.TryGetOpacityShaderForBareTexture(package, materialName, out string opacityShader)
            && L2TwoSidedMaterials.TryGetPackageChainProps(package, opacityShader, out IReadOnlyDictionary<string, string> chainProps))
            return Evaluate(package, opacityShader, chainProps);

        Eval eval = BareTexture(materialName);
        if (L2Ue2PlainTextureFlags.TryGetMaskedCutout(package, materialName, out bool cutout) && cutout)
        {
            eval.AlphaTest = true;
            eval.HasAlphaRef = true;
            eval.AlphaRef = 127;
        }
        else if (L2Ue2PlainTextureFlags.TryGetBareAlphaBlend(package, materialName, out bool alphaBlend) && alphaBlend)
        {
            string stem = L2ActorMaterialSetup.NormalizePropsKey(materialName);
            string qual = package + "." + stem;
            eval.DiffuseTexture = qual;
            eval.OpacityTexture = qual;
            eval.OutputBlending = "OB_Normal";
            eval.SrcBlend = 5;
            eval.DstBlend = 10;
            eval.ZWrite = true;
        }
        if (L2Ue2PlainTextureFlags.TryGetTwoSided(package, materialName, out bool twoSided) && twoSided)
            eval.TwoSided = true;
        return eval;
    }

    public static Eval Evaluate(string materialName, IReadOnlyDictionary<string, string> propsByName)
        => Evaluate(null, materialName, propsByName);

    public static Eval Evaluate(string chainPackage, string materialName, IReadOnlyDictionary<string, string> propsByName)
    {
        var eval = new Eval { MaterialName = materialName ?? "" };
        if (string.IsNullOrEmpty(materialName) || propsByName == null ||
            !TryGet(propsByName, materialName, out string stored))
        {
            Error(eval, materialName, "Shader", "missing props");
            return eval;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ctx = new Ctx(materialName, chainPackage, propsByName, seen, eval);
        ExecuteRoot(ctx, materialName, Body(stored), eval);
        ApplyBlend(eval);
        return eval;
    }

    /// <summary>
    /// The world chain upgrades imported materials (Standard, SpeedTree, and other
    /// non-pipeline shaders). Sky, UI, effects, terrain splats, and water already
    /// have a client shader and must not be retargeted to another package's diffuse.
    /// </summary>
    public static bool CanUpgradeShader(string shaderName)
    {
        if (string.IsNullOrEmpty(shaderName))
            return true;
        if (shaderName.StartsWith("Hidden/L2/", StringComparison.Ordinal))
            return false;
        if (!shaderName.StartsWith("L2/", StringComparison.Ordinal))
            return true;
        if (shaderName.StartsWith("L2/Sky/", StringComparison.Ordinal)
            || shaderName.StartsWith("L2/UI/", StringComparison.Ordinal)
            || shaderName.StartsWith("L2/Effects/", StringComparison.Ordinal)
            || shaderName.StartsWith("L2/World/Terrain", StringComparison.Ordinal)
            || shaderName.StartsWith("L2/World/Water", StringComparison.Ordinal))
            return false;
        return true;
    }

    public static bool NeedsChainShader(Eval eval)
    {
        if (eval == null)
            return false;
        if (!string.IsNullOrEmpty(eval.OpacityTexture) && eval.OpacityTexture != eval.DiffuseTexture)
            return true;
        if (!string.IsNullOrEmpty(eval.SpecularTexture) || !string.IsNullOrEmpty(eval.SpecularityMaskTexture))
            return true;
        if (!string.IsNullOrEmpty(eval.SelfIlluminationTexture))
            return true;
        if (!string.IsNullOrEmpty(eval.DetailTexture))
            return true;
        if (!string.IsNullOrEmpty(eval.EnvTexture) || eval.CombineOp >= 0)
            return true;
        if (Animated(eval.DiffuseUv) || Animated(eval.OpacityUv) || Animated(eval.SpecularUv) ||
            Animated(eval.SelfIllumUv) || Animated(eval.CombineUv))
            return true;
        if (!string.IsNullOrEmpty(eval.OutputBlending) && eval.OutputBlending != "OB_Normal" && eval.OutputBlending != "OB_Masked")
            return true;
        if (!string.IsNullOrEmpty(eval.FrameBufferBlending) &&
            eval.FrameBufferBlending != "FB_Overwrite" && eval.FrameBufferBlending != "FB_AlphaBlend")
            return true;
        return false;
    }

    /// <summary>UE2 rotator yaw: 65536 units = one turn. Yaw 0 pans +U.</summary>
    public static Vector2 PanVelocity(float panRate, int yaw)
    {
        float turns = yaw / 65536f;
        float ang = turns * Mathf.PI * 2f;
        return new Vector2(Mathf.Cos(ang) * panRate, Mathf.Sin(ang) * panRate);
    }

    public static UvSample SampleUv(UvMod mod, float time)
    {
        var sample = new UvSample
        {
            ScaleU = mod.ScaleU == 0f ? 1f : mod.ScaleU,
            ScaleV = mod.ScaleV == 0f ? 1f : mod.ScaleV,
            OffsetU = mod.OffsetU + mod.PanU * time,
            OffsetV = mod.OffsetV + mod.PanV * time,
        };
        if (!mod.Oscillate)
            return sample;
        ApplyOsc(ref sample.ScaleU, ref sample.OffsetU, mod.OscUType, mod.OscURate, mod.OscUPhase, mod.OscUAmp, mod.OscUOffset, time);
        ApplyOsc(ref sample.ScaleV, ref sample.OffsetV, mod.OscVType, mod.OscVRate, mod.OscVPhase, mod.OscVAmp, mod.OscVOffset, time);
        if (Mathf.Abs(mod.RotTurns) > 1e-8f)
        {
            float ang = mod.RotTurns * Mathf.PI * 2f;
            float c = Mathf.Cos(ang);
            float s = Mathf.Sin(ang);
            float u = sample.OffsetU - 0.5f;
            float v = sample.OffsetV - 0.5f;
            sample.OffsetU = u * c - v * s + 0.5f;
            sample.OffsetV = u * s + v * c + 0.5f;
        }
        return sample;
    }

    public static string ShortName(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return reference;
        int dot = reference.LastIndexOf('.');
        return dot >= 0 ? reference.Substring(dot + 1) : reference;
    }

    public static string PackageName(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        int dot = reference.LastIndexOf('.');
        // L2_Skies.Shaders.HazeRing_Final is package L2_Skies, group Shaders.
        // Only the group/object separator is structural, not the package name.
        return dot > 0 ? reference.Substring(0, reference.IndexOf('.')) : null;
    }

    /// <summary>Group segment for <c>Package.Group.Name</c> references; null when only <c>Package.Name</c>.</summary>
    public static string GroupSegment(string reference)
    {
        if (string.IsNullOrEmpty(reference))
            return null;
        int first = reference.IndexOf('.');
        if (first < 0)
            return null;
        int last = reference.LastIndexOf('.');
        if (last <= first)
            return null;
        return reference.Substring(first + 1, last - first - 1);
    }

    sealed class Ctx
    {
        public readonly string Root;
        public readonly string ChainPackage;
        public readonly IReadOnlyDictionary<string, string> Props;
        public readonly HashSet<string> Seen;
        public readonly Eval Eval;
        public int Depth;
        public string CurrentQualified;

        public Ctx(string root, string chainPackage, IReadOnlyDictionary<string, string> props, HashSet<string> seen, Eval eval)
        {
            Root = root;
            ChainPackage = chainPackage;
            Props = props;
            Seen = seen;
            Eval = eval;
            CurrentQualified = root;
        }
    }

    struct Slot
    {
        public MaterialOperandKind OperandKind;
        public string Texture;
        public int USize;
        public int VSize;
        public UvMod Uv;
        public int CombineOp;
        public int AlphaOp;
        public string CombineTexture;
        public string CombineMask;
        public bool CombineMaskUsesVertexColor;
        public UvMod CombineUv;
        public bool CombineInvertMask;
        public bool CombineModulate2X;
        public bool CombineModulate4X;
        public bool HasCombineMaterial2Fade;
        public CombineMaterial2Kind CombineMaterial2Kind;
        public Color CombineFadeColor1;
        public Color CombineFadeColor2;
        public float CombineFadePeriod;
        public float CombineFadePhase;
        public int CombineFadeType;
        public int EnvType;
        public bool IsEnv;

        public static Slot Empty => new Slot
        {
            Uv = UvMod.Identity,
            CombineOp = -1,
            AlphaOp = -1,
            EnvType = -1,
            OperandKind = MaterialOperandKind.Unresolved,
            CombineMaterial2Kind = CombineMaterial2Kind.None,
        };
    }

    static void ExecuteRoot(Ctx ctx, string name, string body, Eval eval)
    {
        Dictionary<string, string> props = ParseProps(body, eval, name, InferOp(body));
        string op = props.TryGetValue("Class", out string cls) && !string.IsNullOrEmpty(cls) ? cls : InferOp(body);
        eval.Op = op;
        if (!KnownOps.Contains(op) && op != "Shader")
        {
            Error(eval, eval.MaterialName, op, "unknown op");
            return;
        }
        RejectUnknown(eval, op, props);
        if (op == "ColorModifier")
        {
            ReadColorModifier(eval, props);
        }
        if (op == "FinalBlend")
        {
            ReadFinalBlendFlags(eval, props);
            if (props.TryGetValue("Material", out string child) && !IsNone(child))
                MergeSlot(eval, ResolveRef(ctx, child, "FinalBlend"), asDiffuse: true);
            return;
        }
        if (op != "Shader")
        {
            MergeSlot(eval, ResolveNode(ctx, name, body, op), asDiffuse: true);
            return;
        }

        ReadShaderFlags(eval, props);
        AssignShaderSlot(ctx, eval, props, "Diffuse", SlotKind.Diffuse);
        AssignShaderSlot(ctx, eval, props, "Opacity", SlotKind.Opacity);
        AssignShaderSlot(ctx, eval, props, "Specular", SlotKind.Specular);
        AssignShaderSlot(ctx, eval, props, "SpecularityMask", SlotKind.SpecMask);
        AssignShaderSlot(ctx, eval, props, "SelfIllumination", SlotKind.SelfIllum);
        AssignShaderSlot(ctx, eval, props, "SelfIlluminationMask", SlotKind.SelfIllumMask);
        AssignShaderSlot(ctx, eval, props, "Detail", SlotKind.Detail);
        if (props.TryGetValue("DetailScale", out string scaleRaw) &&
            float.TryParse(scaleRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
            eval.DetailScale = scale;
        else if (!string.IsNullOrEmpty(eval.DetailTexture))
            Error(eval, eval.MaterialName, "Shader", "property DetailScale missing");

        if (string.IsNullOrEmpty(eval.DiffuseTexture) &&
            props.TryGetValue("FallbackMaterial", out string fallback) && !IsNone(fallback))
        {
            Slot fb = ResolveRef(ctx, fallback, "Shader");
            if (!string.IsNullOrEmpty(fb.Texture))
                MergeSlot(eval, fb, asDiffuse: true);
        }
        if (props.TryGetValue("DefaultMaterial", out string def) && !IsNone(def))
            Error(eval, eval.MaterialName, "Shader", "property DefaultMaterial is set and not executed");
        FlagUnexecutedShader(eval, props);
    }

    enum SlotKind { Diffuse, Opacity, Specular, SpecMask, SelfIllum, SelfIllumMask, Detail }

    static void AssignShaderSlot(Ctx ctx, Eval eval, Dictionary<string, string> props, string key, SlotKind kind)
    {
        if (!props.TryGetValue(key, out string raw) || IsNone(raw))
            return;
        Slot slot = ResolveRef(ctx, raw, "Shader");
        switch (kind)
        {
            case SlotKind.Diffuse:
                MergeSlot(eval, slot, asDiffuse: true);
                break;
            case SlotKind.Opacity:
                eval.OpacityTexture = slot.Texture;
                eval.OpacityUv = slot.Uv;
                break;
            case SlotKind.Specular:
                if (slot.IsEnv)
                {
                    eval.EnvTexture = slot.Texture;
                    eval.EnvMapType = slot.EnvType;
                    eval.SpecularUv = slot.Uv;
                }
                else
                {
                    eval.SpecularTexture = slot.Texture;
                    eval.SpecularUv = slot.Uv;
                }
                break;
            case SlotKind.SpecMask:
                eval.SpecularityMaskTexture = slot.Texture;
                break;
            case SlotKind.SelfIllum:
                if (slot.IsEnv)
                {
                    eval.SelfIllumEnvTexture = slot.Texture;
                    eval.SelfIllumEnvMapType = slot.EnvType;
                    eval.SelfIllumUv = slot.Uv;
                }
                else
                {
                    eval.SelfIlluminationTexture = slot.Texture;
                    eval.SelfIllumUv = slot.Uv;
                }
                break;
            case SlotKind.SelfIllumMask:
                eval.SelfIlluminationMaskTexture = slot.Texture;
                break;
            case SlotKind.Detail:
                eval.DetailTexture = slot.Texture;
                break;
        }
    }

    static void MergeSlot(Eval eval, Slot slot, bool asDiffuse)
    {
        if (!asDiffuse)
            return;
        eval.DiffuseTexture = slot.Texture;
        eval.DiffuseUSize = slot.USize;
        eval.DiffuseVSize = slot.VSize;
        eval.DiffuseUv = slot.Uv;
        if (slot.CombineOp >= 0)
        {
            eval.CombineOp = slot.CombineOp;
            eval.AlphaOp = slot.AlphaOp;
            eval.CombineTexture = slot.CombineTexture;
            eval.CombineMaskTexture = slot.CombineMask;
            eval.CombineMaskUsesVertexColor = slot.CombineMaskUsesVertexColor;
            eval.CombineUv = slot.CombineUv;
            eval.CombineInvertMask = slot.CombineInvertMask;
            eval.CombineModulate2X = slot.CombineModulate2X;
            eval.CombineModulate4X = slot.CombineModulate4X;
            eval.HasCombineMaterial2Fade = slot.HasCombineMaterial2Fade;
            eval.CombineMaterial2 = slot.CombineMaterial2Kind;
            eval.CombineFadeColor1 = slot.CombineFadeColor1;
            eval.CombineFadeColor2 = slot.CombineFadeColor2;
            eval.CombineFadePeriod = slot.CombineFadePeriod;
            eval.CombineFadePhase = slot.CombineFadePhase;
            eval.CombineFadeType = slot.CombineFadeType;
        }
        if (slot.IsEnv)
        {
            eval.EnvTexture = slot.Texture;
            eval.EnvMapType = slot.EnvType;
        }
    }

    static Slot ResolveRef(Ctx ctx, string raw, string viaOp)
    {
        Slot empty = Slot.Empty;
        if (IsNone(raw))
            return empty;
        Match m = ObjRefRe.Match(raw.Trim());
        if (!m.Success)
        {
            Error(ctx.Eval, ctx.Root, viaOp, "unparsed reference '" + raw + "'");
            return empty;
        }
        string op = m.Groups[1].Value;
        string full = m.Groups[2].Value;
        string shortName = ShortName(full);
        if (!KnownOps.Contains(op))
        {
            Error(ctx.Eval, ctx.Root, op, "'" + shortName + "' unknown op");
            return empty;
        }
        string qualified = full;
        if (!TryGet(ctx.Props, qualified, out string stored))
            stored = null;
        if (stored == null
            && !string.IsNullOrEmpty(ctx.ChainPackage)
            && !L2Ue2PropsRefCatalog.TryResolveProps(ctx.ChainPackage, full, ctx.Props, out qualified, out stored))
        {
            qualified = full;
        }
        if (stored == null
            && !string.IsNullOrEmpty(ctx.ChainPackage)
            && !string.IsNullOrEmpty(shortName))
        {
            string refPackage = PackageName(full);
            // Nested import ids inside one .utx (Texture'aden.nationalC_cross2' in aden_memorial_t)
            // are Package.Name only — not Package.Group.Name. Never alias a different package/group.
            string nestedImportId = !string.IsNullOrEmpty(refPackage)
                ? refPackage + "." + shortName
                : null;
            if (!string.IsNullOrEmpty(refPackage)
                && !string.IsNullOrEmpty(nestedImportId)
                && string.Equals(full, nestedImportId, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(refPackage, ctx.ChainPackage, StringComparison.OrdinalIgnoreCase)
                && L2TwoSidedMaterials.TryGetPackageProps(ctx.ChainPackage, shortName, out string ownPkgBody))
            {
                stored = ownPkgBody;
                qualified = ctx.ChainPackage + "." + shortName;
            }
        }
        // Texture'Pkg.Name' identity is the reference itself. Object dumps are
        // optional (USize/VSize only). Missing dumps must not clear the name —
        // foliage AlphaTest still needs Diffuse/Opacity identity.
        // Engine.u: UCubemap extends UTexture — leaf env-map payload, same as Texture identity.
        if (op == "Texture" || op == "Cubemap")
        {
            empty.Texture = full;
            empty.OperandKind = MaterialOperandKind.Texture;
            if (full.StartsWith("export:", StringComparison.Ordinal)
                && stored != null)
            {
                // Object references carry only the numeric export id; its
                // export object carries the canonical package.group.name.
                string propsName = ParseProps(Body(stored), ctx.Eval, qualified, "Texture")
                    .TryGetValue("Name", out string exportedName) ? exportedName : null;
                if (!string.IsNullOrEmpty(propsName))
                    empty.Texture = propsName;
            }
            if (stored != null)
            {
                // Texture U/VSize are UE2 projection units, not Unity's resized
                // import dimensions. Preserve them from the lossless package dump.
                Dictionary<string, string> textureProps = ParseProps(Body(stored), ctx.Eval, qualified, "Texture");
                TryInt(textureProps, "USize", out empty.USize);
                TryInt(textureProps, "VSize", out empty.VSize);
            }
            return empty;
        }
        if (stored == null)
        {
            Error(ctx.Eval, ctx.Root, op, "'" + qualified + "' missing props (index "
                + L2TwoSidedMaterials.PropsIndexRelative + ")");
            return empty;
        }
        return ResolveNode(ctx, qualified, Body(stored), op);
    }

    static Slot ResolveNode(Ctx ctx, string name, string body, string op)
    {
        Slot slot = Slot.Empty;
        if (ctx.Depth > 8 || !ctx.Seen.Add(name))
            throw ChainFailure(ctx, op, "'" + name + "' chain depth exceeded");
        ctx.Depth++;
        string previousQualified = ctx.CurrentQualified;
        ctx.CurrentQualified = name;
        Dictionary<string, string> props = ParseProps(body, ctx.Eval, name, op);
        RejectUnknown(ctx.Eval, op, props);
        ReadTexModifier(ctx, op, props);
        switch (op)
        {
            case "TexPanner":
            case "TexPannerTriggered":
                slot = ResolvePanner(ctx, props);
                break;
            case "TexOscillator":
            case "TexOscillatorTriggered":
                slot = ResolveOscillator(ctx, props);
                break;
            case "TexScaler":
                slot = ResolveScaler(ctx, props);
                break;
            case "TexRotator":
                slot = ResolveRotator(ctx, props);
                break;
            case "TexEnvMap":
                slot = ResolveEnv(ctx, props);
                break;
            case "Combiner":
                slot = ResolveCombiner(ctx, props);
                break;
            case "TexCoordSource":
                slot = ResolveTexCoordSource(ctx, props);
                break;
            case "VertexColor":
                slot.OperandKind = MaterialOperandKind.VertexColor;
                break;
            case "FadeColor":
                slot = ResolveFadeColor(ctx, props);
                break;
            case "Shader":
                // A Shader inside a ColorModifier/FinalBlend is still a child
                // slot, not the outer material blend. Preserve its own Opacity
                // and UV modifiers while returning the diffuse slot upward.
                if (props.TryGetValue("Diffuse", out string shaderDiffuse) && !IsNone(shaderDiffuse))
                    slot = ResolveRef(ctx, shaderDiffuse, "Shader");
                if (props.TryGetValue("Opacity", out string shaderOpacity) && !IsNone(shaderOpacity))
                {
                    Slot opacity = ResolveRef(ctx, shaderOpacity, "Shader");
                    ctx.Eval.OpacityTexture = opacity.Texture;
                    ctx.Eval.OpacityUv = opacity.Uv;
                }
                break;
            case "FinalBlend":
                ReadFinalBlendFlags(ctx.Eval, props);
                if (props.TryGetValue("Material", out string mat) && !IsNone(mat))
                    slot = ResolveRef(ctx, mat, "FinalBlend");
                break;
            case "ColorModifier":
                ReadColorModifier(ctx.Eval, props);
                if (props.TryGetValue("Material", out string colorMat) && !IsNone(colorMat))
                    slot = ResolveRef(ctx, colorMat, "ColorModifier");
                break;
            default:
                Error(ctx.Eval, ctx.Root, op, "'" + name + "' unknown op");
                break;
        }
        ctx.Depth--;
        ctx.CurrentQualified = previousQualified;
        ctx.Seen.Remove(name);
        return slot;
    }

    /// <summary>
    /// Engine.u <c>TexModifier</c> fields every TexPanner/TexOscillator/TexScaler carries in a
    /// lossless dump. <c>TexCoordProjected</c> is read but not executed: the renderer samples the
    /// material's own UV stream, so a projected source is a real divergence and is reported.
    /// <c>TCS_NoChange</c> (13) is the only source the chain reproduces.
    /// </summary>
    static void ReadTexModifier(Ctx ctx, string op, Dictionary<string, string> props)
    {
        if (props.TryGetValue("TexCoordSource", out string source)
            && TryEnum(source, "TCS_", out _, out string sourceName)
            && !IsExecutedTexCoordSource(op, sourceName))
        {
            Error(ctx.Eval, ctx.Root, op, "property TexCoordSource '" + sourceName + "' is set and not executed");
        }
        if (props.TryGetValue("TexCoordCount", out string count)
            && TryEnum(count, "TCN_", out _, out string countName)
            && !IsExecutedTexCoordCount(op, countName))
        {
            Error(ctx.Eval, ctx.Root, op, "property TexCoordCount '" + countName + "' is set and not executed");
        }
        if (Bool(props, "TexCoordProjected"))
            Error(ctx.Eval, ctx.Root, op, "property TexCoordProjected is set and not executed");
    }

    /// <summary>
    /// <see cref="TexEnvMap"/> env slots use 3D coords: camera-space
    /// (<c>TCS_CameraEnvMapCoords</c>) or world-space (<c>TCS_WorldEnvMapCoords</c>), both executed
    /// via <see cref="ResolveEnv"/> with <c>TCN_3DCoords</c>.
    /// </summary>
    static bool IsExecutedTexCoordSource(string op, string sourceName)
    {
        if (sourceName == "TCS_NoChange")
            return true;
        if (op == "TexCoordSource" && sourceName.StartsWith("TCS_Stream", StringComparison.Ordinal))
            return true;
        return op == "TexEnvMap"
               && (sourceName == "TCS_CameraEnvMapCoords" || sourceName == "TCS_WorldEnvMapCoords");
    }

    static bool IsExecutedTexCoordCount(string op, string countName)
    {
        if (countName == "TCN_2DCoords")
            return true;
        return op == "TexEnvMap" && countName == "TCN_3DCoords";
    }

    static Slot ResolvePanner(Ctx ctx, Dictionary<string, string> props)
    {
        Slot slot = Child(ctx, props, "TexPanner");
        // Engine.u/TexPanner.uc defaultproperties: PanRate=0.1.
        // The dump stores only non-default tags. Absent PanDirection means yaw 0.
        float rate = PropFloat(ctx, props, "TexPanner", "PanRate", 0.1f);
        int yaw = 0;
        if (props.TryGetValue("PanDirection", out string dirRaw) && !TryYaw(dirRaw, out yaw))
        {
            Error(ctx.Eval, ctx.Root, "TexPanner", "property PanDirection unparseable: " + dirRaw);
            return slot;
        }
        Vector2 vel = PanVelocity(rate, yaw);
        slot.Uv.PanU += vel.x;
        slot.Uv.PanV += vel.y;
        return slot;
    }

    static Slot ResolveOscillator(Ctx ctx, Dictionary<string, string> props)
    {
        Slot slot = Child(ctx, props, "TexOscillator");
        // Engine.u/TexOscillator.uc defaultproperties: rates 1.0, phases 0,
        // amplitudes 0.1, types OT_Pan. Absent keys mean those defaults.
        float ur = PropFloat(ctx, props, "TexOscillator", "UOscillationRate", 1f);
        float vr = PropFloat(ctx, props, "TexOscillator", "VOscillationRate", 1f);
        float up = PropFloat(ctx, props, "TexOscillator", "UOscillationPhase", 0f);
        float vp = PropFloat(ctx, props, "TexOscillator", "VOscillationPhase", 0f);
        float ua = PropFloat(ctx, props, "TexOscillator", "UOscillationAmplitude", 0.1f);
        float va = PropFloat(ctx, props, "TexOscillator", "VOscillationAmplitude", 0.1f);
        int ut = PropOscType(ctx, props, "TexOscillator", "UOscillationType");
        int vt = PropOscType(ctx, props, "TexOscillator", "VOscillationType");
        TryFloat(props, "UOffset", out float uo);
        TryFloat(props, "VOffset", out float vo);
        slot.Uv.Oscillate = true;
        slot.Uv.OscUType = ut;
        slot.Uv.OscVType = vt;
        slot.Uv.OscURate = ur;
        slot.Uv.OscVRate = vr;
        slot.Uv.OscUPhase = up;
        slot.Uv.OscVPhase = vp;
        slot.Uv.OscUAmp = ua;
        slot.Uv.OscVAmp = va;
        slot.Uv.OscUOffset = uo;
        slot.Uv.OscVOffset = vo;
        return slot;
    }

    static Slot ResolveScaler(Ctx ctx, Dictionary<string, string> props)
    {
        Slot slot = Child(ctx, props, "TexScaler");
        // Engine.u/TexScaler.uc defaultproperties: UScale=1.0, VScale=1.0.
        float us = PropFloat(ctx, props, "TexScaler", "UScale", 1f);
        float vs = PropFloat(ctx, props, "TexScaler", "VScale", 1f);
        TryFloat(props, "UOffset", out float uo);
        TryFloat(props, "VOffset", out float vo);
        slot.Uv.ScaleU *= us;
        slot.Uv.ScaleV *= vs;
        slot.Uv.OffsetU += uo;
        slot.Uv.OffsetV += vo;
        return slot;
    }

    static Slot ResolveEnv(Ctx ctx, Dictionary<string, string> props)
    {
        Slot slot = Child(ctx, props, "TexEnvMap");
        // Engine.u/TexEnvMap.uc defaultproperties: EnvMapType=1 (EM_CameraSpace).
        int envType;
        if (!props.TryGetValue("EnvMapType", out string raw))
        {
            envType = 1;
        }
        else
        {
            if (!TryEnum(raw, "EM_", out envType, out string envName))
            {
                Error(ctx.Eval, ctx.Root, "TexEnvMap", "property EnvMapType invalid");
                return slot;
            }
            if (envName != "EM_WorldSpace" && envName != "EM_CameraSpace" && envName != "EM_Sphere" && envName != "EM_SphereMap")
            {
                Error(ctx.Eval, ctx.Root, "TexEnvMap", "property EnvMapType '" + envName + "' unknown");
                return slot;
            }
        }
        slot.IsEnv = true;
        slot.EnvType = envType;
        return slot;
    }

    // Combiner.uc EColorOperation / EAlphaOperation — which operands the native combine reads.
    static bool CombinerUsesMaterial1(string combineName)
    {
        return combineName != "CO_Use_Color_From_Material2" && combineName != "CO_Use_Color_From_Mask";
    }

    static bool CombinerUsesMaterial2(string combineName)
    {
        return combineName != "CO_Use_Color_From_Material1" && combineName != "CO_Use_Color_From_Mask";
    }

    static bool CombinerUsesMaskColor(string combineName)
    {
        return combineName == "CO_Use_Color_From_Mask";
    }

    static bool OperandResolved(Slot slot, string operandOp)
    {
        return operandOp switch
        {
            "FadeColor" => slot.OperandKind == MaterialOperandKind.FadeColor,
            "Combiner" => slot.OperandKind == MaterialOperandKind.Combiner,
            "VertexColor" => slot.OperandKind == MaterialOperandKind.VertexColor,
            "TexCoordSource" => slot.OperandKind == MaterialOperandKind.Texture && !string.IsNullOrEmpty(slot.Texture),
            _ => slot.OperandKind == MaterialOperandKind.Texture && !string.IsNullOrEmpty(slot.Texture),
        };
    }

    static void EnsureCombinerOperand(Ctx ctx, string which, string raw, string operandOp, Slot operand)
    {
        if (operandOp == "FadeColor" && which == "Material1")
            throw ChainFailure(ctx, "Combiner", which + " FadeColor is not supported: " + raw);
        if (operandOp == "Combiner" && operand.OperandKind == MaterialOperandKind.Combiner)
            return;
        if (!OperandResolved(operand, operandOp))
            throw ChainFailure(ctx, "Combiner", which + " unresolved: " + raw);
    }

    static void CopyCombinerMaterial2(ref Slot slot, Slot operand)
    {
        if (operand.OperandKind == MaterialOperandKind.Combiner)
        {
            slot.CombineTexture = operand.CombineTexture;
            slot.CombineUv = operand.CombineUv.ScaleU == 0f ? UvMod.Identity : operand.CombineUv;
        }
        else
        {
            slot.CombineTexture = operand.Texture;
            slot.CombineUv = operand.Uv.ScaleU == 0f ? UvMod.Identity : operand.Uv;
        }

        slot.HasCombineMaterial2Fade = operand.OperandKind == MaterialOperandKind.FadeColor
                                       || operand.HasCombineMaterial2Fade;
        slot.CombineMaterial2Kind = operand.OperandKind == MaterialOperandKind.FadeColor
            ? CombineMaterial2Kind.FadeColor
            : operand.CombineMaterial2Kind == CombineMaterial2Kind.None
                ? CombineMaterial2Kind.Texture
                : operand.CombineMaterial2Kind;
        slot.CombineFadeColor1 = operand.CombineFadeColor1;
        slot.CombineFadeColor2 = operand.CombineFadeColor2;
        slot.CombineFadePeriod = operand.CombineFadePeriod;
        slot.CombineFadePhase = operand.CombineFadePhase;
        slot.CombineFadeType = operand.CombineFadeType;
    }

    static Slot ResolveTexCoordSource(Ctx ctx, Dictionary<string, string> props)
    {
        if (!props.TryGetValue("Material", out string mat) || IsNone(mat))
            throw ChainFailure(ctx, "TexCoordSource", "property Material missing");
        Slot slot = ResolveRef(ctx, mat, "TexCoordSource");
        if (props.TryGetValue("TexCoordSource", out string tcs)
            && TryEnum(tcs, "TCS_", out _, out string sourceName)
            && !IsExecutedTexCoordSource("TexCoordSource", sourceName))
        {
            Error(ctx.Eval, ctx.Root, "TexCoordSource", "property TexCoordSource '" + sourceName + "' is set and not executed");
        }
        return slot;
    }

    static Slot ResolveCombiner(Ctx ctx, Dictionary<string, string> props)
    {
        Slot slot = Slot.Empty;
        if (!props.TryGetValue("CombineOperation", out string cop) || !TryEnum(cop, "CO_", out int combine, out string combineName))
            throw ChainFailure(ctx, "Combiner", "property CombineOperation missing");
        if (!KnownCombine(combineName))
            throw ChainFailure(ctx, "Combiner", "property CombineOperation '" + combineName + "' unknown");
        slot.CombineOp = combine;
        int alpha = 0;
        string alphaName = "AO_Use_Mask";
        if (props.TryGetValue("AlphaOperation", out string aop))
        {
            if (!TryEnum(aop, "AO_", out alpha, out alphaName))
                throw ChainFailure(ctx, "Combiner", "property AlphaOperation unparseable: " + aop);
            if (!KnownAlpha(alphaName))
                throw ChainFailure(ctx, "Combiner", "property AlphaOperation '" + alphaName + "' unknown");
        }
        slot.AlphaOp = alpha;

        if (CombinerUsesMaterial1(combineName))
        {
            if (!props.TryGetValue("Material1", out string m1) || IsNone(m1))
                throw ChainFailure(ctx, "Combiner", "property Material1 missing for " + combineName);
            string operandOp = ObjRefRe.Match(m1.Trim()).Groups[1].Value;
            Slot a = ResolveRef(ctx, m1, "Combiner");
            EnsureCombinerOperand(ctx, "Material1", m1, operandOp, a);
            if (operandOp == "Combiner" && a.OperandKind == MaterialOperandKind.Combiner)
                slot = a;
            else
            {
                slot.Texture = a.Texture;
                slot.Uv = a.Uv;
            }
        }

        if (CombinerUsesMaterial2(combineName))
        {
            if (!props.TryGetValue("Material2", out string m2) || IsNone(m2))
                throw ChainFailure(ctx, "Combiner", "property Material2 missing for " + combineName);
            string operandOp = ObjRefRe.Match(m2.Trim()).Groups[1].Value;
            Slot b = ResolveRef(ctx, m2, "Combiner");
            EnsureCombinerOperand(ctx, "Material2", m2, operandOp, b);
            CopyCombinerMaterial2(ref slot, b);
        }

        if (CombinerUsesMaskColor(combineName) && (!props.TryGetValue("Mask", out string needMask) || IsNone(needMask)))
            throw ChainFailure(ctx, "Combiner", "property Mask missing for " + combineName);
        if (props.TryGetValue("Mask", out string mask) && !IsNone(mask))
        {
            string maskOp = ObjRefRe.Match(mask.Trim()).Groups[1].Value;
            Slot ms = ResolveRef(ctx, mask, "Combiner");
            if (maskOp == "VertexColor" && ms.OperandKind == MaterialOperandKind.VertexColor)
                slot.CombineMaskUsesVertexColor = true;
            else if (ms.OperandKind == MaterialOperandKind.Texture && !string.IsNullOrEmpty(ms.Texture))
                slot.CombineMask = ms.Texture;
            else
                throw ChainFailure(ctx, "Combiner", "property Mask unresolved: " + mask);
        }

        slot.CombineOp = combine;
        slot.CombineInvertMask = Bool(props, "InvertMask");
        slot.CombineModulate2X = Bool(props, "Modulate2X");
        slot.CombineModulate4X = Bool(props, "Modulate4X");
        if (slot.CombineModulate2X && slot.CombineModulate4X)
            throw ChainFailure(ctx, "Combiner", "properties Modulate2X and Modulate4X are both set");
        slot.OperandKind = MaterialOperandKind.Combiner;
        return slot;
    }

    static Slot ResolveFadeColor(Ctx ctx, Dictionary<string, string> props)
    {
        Slot slot = Slot.Empty;
        if (!TryParseUnrealBgraColor(props, "Color1", out Color c1))
            throw ChainFailure(ctx, "FadeColor", "property Color1 missing");
        if (!TryParseUnrealBgraColor(props, "Color2", out Color c2))
            throw ChainFailure(ctx, "FadeColor", "property Color2 missing");
        slot.HasCombineMaterial2Fade = true;
        slot.OperandKind = MaterialOperandKind.FadeColor;
        slot.CombineMaterial2Kind = CombineMaterial2Kind.FadeColor;
        slot.CombineFadeColor1 = c1;
        slot.CombineFadeColor2 = c2;
        if (props.TryGetValue("FadePeriod", out string periodRaw) &&
            float.TryParse(periodRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out float period) && period > 0f)
            slot.CombineFadePeriod = period;
        if (props.TryGetValue("FadePhase", out string phaseRaw) &&
            float.TryParse(phaseRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out float phase))
            slot.CombineFadePhase = phase;
        if (props.TryGetValue("ColorFadeType", out string typeRaw) &&
            TryEnum(typeRaw, "FC_", out int fadeType, out _))
            slot.CombineFadeType = fadeType;
        else if (props.TryGetValue("ColorFadeType", out typeRaw) &&
                 int.TryParse(typeRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fadeTypeInt))
            slot.CombineFadeType = fadeTypeInt;
        return slot;
    }

    /// <summary>ConstantMaterial/FadeColor.uc GetColor — sinusoidal fade between Color1 and Color2.</summary>
    public static Color SampleFadeColor(Color color1, Color color2, float period, float phase, int fadeType, float timeSeconds)
    {
        if (period <= 0f)
            return color1;
        float t = timeSeconds / period + phase;
        float alpha;
        if (fadeType == 1) // FC_Sinusoidal — FadeColor.uc / UE2 ConstantMaterial
            alpha = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 2f * t);
        else // FC_Linear
            alpha = t - Mathf.Floor(t);
        return Color.Lerp(color1, color2, Mathf.Clamp01(alpha));
    }

    static InvalidOperationException ChainFailure(Ctx ctx, string op, string detail)
    {
        return new InvalidOperationException(
            "[Ue2Material] material " + ctx.Root + " package " + ctx.CurrentQualified + " op " + op + " " + detail);
    }

    static Slot ResolveRotator(Ctx ctx, Dictionary<string, string> props)
    {
        if (props.TryGetValue("TexRotationType", out string typeRaw) &&
            TryEnum(typeRaw, "TR_", out _, out string typeName) &&
            typeName != "TR_FixedRotation" &&
            typeName != "TR_ConstantlyRotating")
            throw ChainFailure(ctx, "TexRotator", "property TexRotationType '" + typeName + "' is not executed");
        Slot slot = Child(ctx, props, "TexRotator");
        if (props.TryGetValue("Rotation", out string rotRaw) && TryYaw(rotRaw, out int yaw))
        {
            UvMod uv = slot.Uv;
            uv.RotTurns = yaw / 65536f;
            slot.Uv = uv;
        }
        if (!string.IsNullOrEmpty(slot.Texture))
            slot.OperandKind = MaterialOperandKind.Texture;
        return slot;
    }

    static Slot Child(Ctx ctx, Dictionary<string, string> props, string op)
    {
        if (!props.TryGetValue("Material", out string mat) || IsNone(mat))
            throw ChainFailure(ctx, op, "property Material missing");
        return ResolveRef(ctx, mat, op);
    }

    static void ReadShaderFlags(Eval eval, Dictionary<string, string> props)
    {
        eval.AlphaTest = Bool(props, "AlphaTest");
        if (props.TryGetValue("AlphaRef", out string ar) &&
            int.TryParse(ar, NumberStyles.Integer, CultureInfo.InvariantCulture, out int alphaRef))
        {
            eval.HasAlphaRef = true;
            eval.AlphaRef = alphaRef;
        }
        else if (eval.AlphaTest)
            Error(eval, eval.MaterialName, "Shader", "property AlphaRef missing");
        eval.TwoSided = Bool(props, "TwoSided");
        eval.TreatAsTwoSided = Bool(props, "TreatAsTwoSided");
        if (props.ContainsKey("ZWrite"))
        {
            eval.HasZWrite = true;
            eval.ZWrite = Bool(props, "ZWrite");
        }
        if (props.TryGetValue("OutputBlending", out string blend) && TryEnum(blend, "OB_", out _, out string blendName))
        {
            eval.OutputBlending = blendName;
            if (!KnownOutput(blendName))
                Error(eval, eval.MaterialName, "Shader", "property OutputBlending '" + blendName + "' unknown");
        }
        if (props.ContainsKey("ModulateStaticLighting2X"))
            eval.ModulateStaticLighting2X = Bool(props, "ModulateStaticLighting2X");
        eval.ModulateSpecular2X = Bool(props, "ModulateSpecular2X");
        eval.PerformLightingOnSpecularPass = Bool(props, "PerformLightingOnSpecularPass");
        if (eval.OutputBlending == "OB_Masked")
        {
            eval.AlphaTest = true;
            // UE2 D3D9 FD3DMaterialStateStage (D3DRenderInterface.cpp): OB_Masked enables
            // D3DRS_ALPHATESTENABLE with D3DRS_ALPHAREF = 0x7F (127/255, AlphaFunc GREATER).
            // Interlude OB_Masked shaders dump AlphaTest=false, AlphaRef=0; leaving AlphaRef=0
            // writes _Cutoff=0 and fails to clip DXT5/mip fringes (#2614).
            if (!eval.HasAlphaRef || eval.AlphaRef == 0)
            {
                eval.HasAlphaRef = true;
                eval.AlphaRef = 127;
            }
        }
    }

    static int Byte(int value)
    {
        if (value < 0)
            value += 256;
        if (value < 0 || value > 255)
            throw new ArgumentOutOfRangeException(nameof(value), "Unreal Color component is not a byte");
        return value;
    }

    static void ReadColorModifier(Eval eval, Dictionary<string, string> props)
    {
        // Engine.u/ColorModifier.uc defaults: opaque white, two-sided.
        eval.HasColorModifier = true;
        eval.HasColor = true;
        eval.Color = Color.white;
        eval.TwoSided = true;
        if (props.TryGetValue("Color", out string color))
        {
            Match match = Regex.Match(color,
                @"R\s*=\s*(-?\d+)\s*,\s*G\s*=\s*(-?\d+)\s*,\s*B\s*=\s*(-?\d+)\s*,\s*A\s*=\s*(-?\d+)",
                RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                Error(eval, eval.MaterialName, "ColorModifier", "property Color unparseable: " + color);
                return;
            }
            // Unreal Color is four unsigned bytes; umodel prints each byte
            // through a signed char. Decode every channel, including alpha.
            eval.Color = new Color(
                Byte(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)) / 255f,
                Byte(int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)) / 255f,
                Byte(int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture)) / 255f,
                Byte(int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture)) / 255f);
        }
        if (props.ContainsKey("RenderTwoSided"))
            eval.TwoSided = Bool(props, "RenderTwoSided");
        bool alphaBlend = !props.ContainsKey("AlphaBlend") || Bool(props, "AlphaBlend");
        // UE2 ColorModifier blends its color against the child Shader's
        // source opacity. Do not replace it with additive One/One.
        eval.SrcBlend = alphaBlend ? 5 : 1;
        eval.DstBlend = alphaBlend ? 10 : 0;
    }

    static void ReadFinalBlendFlags(Eval eval, Dictionary<string, string> props)
    {
        if (props.TryGetValue("FrameBufferBlending", out string blend) && TryEnum(blend, "FB_", out _, out string name))
        {
            eval.FrameBufferBlending = name;
            if (!KnownFrame(name))
                Error(eval, eval.MaterialName, "FinalBlend", "property FrameBufferBlending '" + name + "' unknown");
        }
        else
            Error(eval, eval.MaterialName, "FinalBlend", "property FrameBufferBlending missing");
        if (Bool(props, "AlphaTest"))
            eval.AlphaTest = true;
        if (props.TryGetValue("AlphaRef", out string ar) &&
            int.TryParse(ar, NumberStyles.Integer, CultureInfo.InvariantCulture, out int alphaRef))
        {
            eval.HasAlphaRef = true;
            eval.AlphaRef = alphaRef;
        }
        if (Bool(props, "TwoSided"))
            eval.TwoSided = true;
        if (Bool(props, "TreatAsTwoSided"))
            eval.TreatAsTwoSided = true;
        if (props.ContainsKey("ZWrite"))
        {
            eval.HasZWrite = true;
            eval.ZWrite = Bool(props, "ZWrite");
        }
        if (props.TryGetValue("ZTest", out string ztest) && ztest != "true" && ztest != "false")
            Error(eval, eval.MaterialName, "FinalBlend", "property ZTest '" + ztest + "' unknown");
    }

    static void FlagUnexecutedShader(Eval eval, Dictionary<string, string> props)
    {
        FlagIfSet(eval, props, "NormalMap", "Shader");
        if (Bool(props, "Wireframe"))
            Error(eval, eval.MaterialName, "Shader", "property Wireframe is set and not executed");
        if (Bool(props, "bUseTextureAsHeat"))
            Error(eval, eval.MaterialName, "Shader", "property bUseTextureAsHeat is set and not executed");
        FlagStructMaterial(eval, props, "Opacity_Bio");
        FlagStructMaterial(eval, props, "HeightMap");
        FlagStructMaterial(eval, props, "SpecularMask");
        FlagStructMaterial(eval, props, "GlossinessMask");
        FlagStructMaterial(eval, props, "ReflectionMask");
        FlagStructMaterial(eval, props, "EmissiveMask");
        FlagStructMaterial(eval, props, "SubsurfaceMask");
        FlagStructMaterial(eval, props, "ClipMask");
        FlagIfSet(eval, props, "HeatMaterial", "Shader");
        if (props.TryGetValue("SurfaceType", out string surface) && surface != "0")
            Error(eval, eval.MaterialName, "Shader", "property SurfaceType is set and not executed");
    }

    static void FlagIfSet(Eval eval, Dictionary<string, string> props, string key, string op)
    {
        if (props.TryGetValue(key, out string value) && !IsNone(value))
            Error(eval, eval.MaterialName, op, "property " + key + " is set and not executed");
    }

    static void FlagStructMaterial(Eval eval, Dictionary<string, string> props, string key)
    {
        if (!props.TryGetValue(key, out string value) || value.IndexOf("Material=None", StringComparison.OrdinalIgnoreCase) >= 0)
            return;
        if (value.IndexOf("Material=", StringComparison.OrdinalIgnoreCase) >= 0)
            Error(eval, eval.MaterialName, "Shader", "property " + key + " is set and not executed");
    }

    static void ApplyBlend(Eval eval)
    {
        // ColorModifier is the final material blend, not a regular Shader.
        // OB_Normal on its nested Shader must not reset SrcAlpha/OneMinusSrcAlpha.
        if (eval.HasColorModifier)
            return;
        string frame = eval.FrameBufferBlending;
        string output = eval.OutputBlending;
        if (!string.IsNullOrEmpty(frame))
        {
            switch (frame)
            {
                case "FB_Overwrite": eval.SrcBlend = 1; eval.DstBlend = 0; break;
                case "FB_Modulate": eval.SrcBlend = 2; eval.DstBlend = 0; break;
                case "FB_AlphaBlend":
                case "FB_AlphaModulate_MightNotFogCorrectly":
                    eval.SrcBlend = 5; eval.DstBlend = 10; break;
                // Live-proven L2 Interlude D3DDrv.dll blend table (PTDS_DrawStyle_Reference):
                // Translucent = One/One (additive), Brighten = One/OneMinusSrcColor (screen).
                case "FB_Translucent": eval.SrcBlend = 1; eval.DstBlend = 1; break;
                case "FB_Darken": eval.SrcBlend = 0; eval.DstBlend = 6; break;
                case "FB_Brighten": eval.SrcBlend = 1; eval.DstBlend = 6; break;
                case "FB_Invisible": eval.SrcBlend = 0; eval.DstBlend = 1; break;
            }
            return;
        }
        switch (output)
        {
            case "OB_Modulate": eval.SrcBlend = 2; eval.DstBlend = 0; break;
            case "OB_Translucent": eval.SrcBlend = 1; eval.DstBlend = 1; break;
            case "OB_Brighten": eval.SrcBlend = 1; eval.DstBlend = 6; break;
            case "OB_Darken": eval.SrcBlend = 0; eval.DstBlend = 6; break;
            case "OB_Invisible": eval.SrcBlend = 0; eval.DstBlend = 1; break;
            default:
                // UE2 Shader.Opacity on an OB_Normal shader is alpha-blended: the Opacity alpha
                // replaces the Diffuse alpha and the shader draws SrcAlpha / InvSrcAlpha (UDN
                // MaterialsShaders "Opacity", Unreal Wiki Shader/EOutputBlending OB_Normal). AlphaTest
                // (D3D9 GREATER AlphaRef) and ZWrite are independent states on top of that; neither
                // decides whether the Opacity blends. OB_Masked is a pure cutout and stays unblended.
                // Keying the blend on AlphaTest or ZWrite=false left every Opacity shader with
                // AlphaTest=false + ZWrite=true as opaque quads (login Primitive_INDecotree_02_1:
                // solid rectangular leaf cards). Corpus: 257 AlphaTest + 242 ZWrite=false + 8 of
                // this shape, all Opacity-bearing OB_Normal.
                bool alphaBlendedOpacity = output != "OB_Masked" && !string.IsNullOrEmpty(eval.OpacityTexture);
                eval.SrcBlend = alphaBlendedOpacity ? 5 : 1;
                eval.DstBlend = alphaBlendedOpacity ? 10 : 0;
                // UE2 D3DDrv (FD3DRenderInterface::SetShaderMaterial): an opaque OB_Normal Shader
                // (no Opacity slot, no AlphaTest) always writes depth (D3DRS_ZWRITEENABLE = TRUE).
                // UShader.ZWrite defaults to false in Interlude .utx dumps and is only consulted
                // when the Shader is transparent/opacity-blended; leaving _ZWrite=0 on opaque
                // OB_Normal walls (e.g. SI_V_T.sp_v_wall07b_light on SI_H01_Rf, #2609) causes
                // later-drawn interior geometry and background to overwrite the wall pixels.
                if (!alphaBlendedOpacity && output != "OB_Masked" && !eval.AlphaTest)
                    eval.ZWrite = true;
                break;
        }
    }

    /// <summary>
    /// One axis of UE2 <c>UTexOscillator::GetMatrix</c>. The GPU twin is
    /// <c>L2_Ue2OscAxis</c> in <c>L2WaterCommon.hlsl</c>; both must stay equal.
    ///
    /// The sine argument is in cycles: <c>2*pi*(phase + rate*time)</c>. Pinned by
    /// the live capture of the original FX_E_T <c>ocean-s</c> (V OT_Pan, rate 0.05,
    /// phase 0.3, amplitude 0.05, VOffset 10): at t = 1 the returned matrix has
    /// V translation 0.040451 = 0.05 * sin(2*pi*0.35). The same capture shows
    /// U/VOffset are not added to an OT_Pan translation.
    /// OT_StretchRepeat: <c>1 + amp*sin(2*pi*phase + pi*frac(rate*time))</c>.
    /// OT_Stretch keeps <c>offset + amp*sin</c> as the scale (not verified by a
    /// capture; the only committed user is Orc_Dgn_floor03_Oscil).
    /// </summary>
    public static void ApplyOsc(ref float scale, ref float offset, int type, float rate, float phase, float amp, float baseOffset, float time)
    {
        float s = Mathf.Sin(2f * Mathf.PI * (phase + time * rate));
        switch (type)
        {
            case 0: // OT_Pan
                offset += amp * s;
                break;
            case 1: // OT_Stretch
                scale *= baseOffset + amp * s;
                break;
            case 2: // OT_StretchRepeat
                scale *= 1f + amp * Mathf.Sin(2f * Mathf.PI * phase + Mathf.PI * Frac(time * rate));
                break;
            case 3: // OT_Jitter — UE2 uses appFrand. This path is deterministic for the same time.
                offset += amp * (Frac(s * 43758.5453f) * 2f - 1f);
                break;
            default:
                offset += amp * s;
                break;
        }
    }

    static float Frac(float v) => v - Mathf.Floor(v);

    static bool Animated(UvMod uv)
    {
        return Mathf.Abs(uv.PanU) > 1e-8f || Mathf.Abs(uv.PanV) > 1e-8f || uv.Oscillate ||
               Mathf.Abs(uv.ScaleU - 1f) > 1e-8f || Mathf.Abs(uv.ScaleV - 1f) > 1e-8f ||
               Mathf.Abs(uv.OffsetU) > 1e-8f || Mathf.Abs(uv.OffsetV) > 1e-8f;
    }

    static Dictionary<string, string> ParseProps(string body, Eval eval, string name, string op)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(body))
            return map;
        string[] lines = body.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim().TrimEnd('\r');
            if (line.Length == 0)
                continue;
            Match m = LineRe.Match(line);
            if (!m.Success)
            {
                Error(eval, eval.MaterialName ?? name, op, "unparsed line '" + line + "'");
                continue;
            }
            string key = m.Groups[1].Value;
            string value = m.Groups[2].Value.Trim();
            map[key] = value;
            int bracket = key.IndexOf('[');
            if (bracket > 0 && key.EndsWith("]", StringComparison.Ordinal))
            {
                string indexText = key.Substring(bracket + 1, key.Length - bracket - 2);
                if (indexText == "0")
                    map[key.Substring(0, bracket)] = value;
            }
        }
        return map;
    }

    /// <summary>
    /// Properties that belong to the lossless StaticMesh export rather than to a material operator.
    /// <c>Materials[N]</c> entries carry the collision and vertex-colour flags next to the material
    /// reference, and every exported object carries <c>InternalVersion</c>; they are real authored
    /// fields, so they must not be reported as unknown, but no material operator reads them.
    /// </summary>
    static readonly HashSet<string> StaticExportProps = new HashSet<string>(StringComparer.Ordinal)
    {
        "EnableCollision", "UseSimpleLineCollision", "UseSimpleBoxCollision", "UseSimpleKarmaCollision",
        "UseVertexColor", "InternalVersion",
        // UCubemap / UTexture object dumps (Faces[1..5], Palette, InternalTime[*]).
        "Faces", "Palette", "InternalTime",
        // Cruma dump of TexModifier native matrix / jitter state — not UE2 editable props.
        "M", "CurrentVJitter",
    };

    /// <summary>Every property name the chain knows anywhere, seeded from the per-operator sets.</summary>
    static HashSet<string> KnownAnywhere()
    {
        if (_knownAnywhere != null)
            return _knownAnywhere;

        var known = new HashSet<string>(StringComparer.Ordinal) { "Class", "Name" };
        foreach (HashSet<string> set in AllPropSets())
            known.UnionWith(set);
        known.UnionWith(StaticExportProps);
        _knownAnywhere = known;
        return known;
    }

    static HashSet<string> _knownAnywhere;

    static IEnumerable<HashSet<string>> AllPropSets()
    {
        yield return ShaderProps;
        yield return CombinerProps;
        yield return TexCoordSourceProps;
        yield return VertexColorProps;
        yield return FinalBlendProps;
        yield return ColorModifierProps;
        yield return FadeColorProps;
        yield return PannerProps;
        yield return OscProps;
        yield return EnvProps;
        yield return ScalerProps;
        yield return RotatorProps;
        yield return TexModifierProps;
    }

    /// <summary>
    /// Rejects property names the chain has no reader for, naming the material and the operator.
    /// <para>
    /// The check is against every name known anywhere, not just this operator's set. A lossless dump
    /// flattens the wrapped object into the wrapper's body — 38 committed <c>FinalBlend</c> materials
    /// carry the inner Shader's <c>TreatAsTwoSided</c>, <c>FallbackMaterial</c>, <c>SurfaceType</c>,
    /// <c>bUseTextureAsHeat</c> and <c>HeatMaterial</c> inline — so an operator-scoped check reports
    /// real authored fields as unknown. What it must still catch is a genuine typo or a property no
    /// reader exists for, which is what "unknown" means here.
    /// </para>
    /// </summary>
    static void RejectUnknown(Eval eval, string op, Dictionary<string, string> props)
    {
        HashSet<string> known = KnownAnywhere();
        foreach (var kv in props)
        {
            if (IsKnownPropName(known, kv.Key))
                continue;
            Error(eval, eval.MaterialName, op, "property " + kv.Key + " unknown");
        }
    }

    static bool IsKnownPropName(HashSet<string> known, string key)
    {
        if (known.Contains(key))
            return true;
        int bracket = key.IndexOf('[');
        if (bracket > 0 && key.EndsWith("]", StringComparison.Ordinal))
            return known.Contains(key.Substring(0, bracket));
        return false;
    }

    static string InferOp(string body)
    {
        if (string.IsNullOrEmpty(body))
            return "Shader";
        if (body.IndexOf("CombineOperation", StringComparison.Ordinal) >= 0 ||
            body.IndexOf("Material1", StringComparison.Ordinal) >= 0)
            return "Combiner";
        if (body.IndexOf("FrameBufferBlending", StringComparison.Ordinal) >= 0)
            return "FinalBlend";
        if (body.IndexOf("PanRate", StringComparison.Ordinal) >= 0 ||
            body.IndexOf("PanDirection", StringComparison.Ordinal) >= 0)
            return "TexPanner";
        if (body.IndexOf("UOscillationRate", StringComparison.Ordinal) >= 0 ||
            body.IndexOf("VOscillationRate", StringComparison.Ordinal) >= 0)
            return "TexOscillator";
        if (body.IndexOf("EnvMapType", StringComparison.Ordinal) >= 0)
            return "TexEnvMap";
        if (body.IndexOf("ColorFadeType", StringComparison.Ordinal) >= 0 ||
            body.IndexOf("FadePeriod", StringComparison.Ordinal) >= 0)
            return "FadeColor";
        if (body.IndexOf("UScale", StringComparison.Ordinal) >= 0 ||
            body.IndexOf("VScale", StringComparison.Ordinal) >= 0)
            return "TexScaler";
        if (body.IndexOf("Material =", StringComparison.Ordinal) >= 0
            && body.IndexOf("Diffuse", StringComparison.Ordinal) < 0
            && body.IndexOf("CombineOperation", StringComparison.Ordinal) < 0
            && body.IndexOf("FrameBufferBlending", StringComparison.Ordinal) < 0)
            return "TexCoordSource";
        return "Shader";
    }

    static bool KnownOutput(string name)
    {
        switch (name)
        {
            case "OB_Normal":
            case "OB_Masked":
            case "OB_Modulate":
            case "OB_Translucent":
            case "OB_Invisible":
            case "OB_Brighten":
            case "OB_Darken":
                return true;
            default:
                return false;
        }
    }

    static bool KnownFrame(string name)
    {
        switch (name)
        {
            case "FB_Overwrite":
            case "FB_Modulate":
            case "FB_AlphaBlend":
            case "FB_AlphaModulate_MightNotFogCorrectly":
            case "FB_Translucent":
            case "FB_Darken":
            case "FB_Brighten":
            case "FB_Invisible":
                return true;
            default:
                return false;
        }
    }

    static bool KnownCombine(string name)
    {
        switch (name)
        {
            case "CO_Use_Color_From_Material1":
            case "CO_Use_Color_From_Material2":
            case "CO_Multiply":
            case "CO_Add":
            case "CO_Subtract":
            case "CO_AlphaBlend_With_Mask":
            case "CO_Add_With_Mask_Modulation":
            case "CO_Use_Color_From_Mask":
                return true;
            default:
                return false;
        }
    }

    static bool KnownAlpha(string name)
    {
        switch (name)
        {
            case "AO_Use_Mask":
            case "AO_Multiply":
            case "AO_Add":
            case "AO_Use_Alpha_From_Material1":
            case "AO_Use_Alpha_From_Material2":
                return true;
            default:
                return false;
        }
    }

    static bool TryOscType(Dictionary<string, string> props, string key, out int type)
    {
        type = 0;
        if (!props.TryGetValue(key, out string raw))
            return false;
        if (!TryEnum(raw, "OT_", out type, out string name))
            return false;
        return name == "OT_Pan" || name == "OT_Stretch" || name == "OT_StretchRepeat" || name == "OT_Jitter";
    }

    static bool TryEnum(string raw, string prefix, out int index, out string name)
    {
        index = 0;
        name = null;
        if (string.IsNullOrEmpty(raw))
            return false;
        Match m = EnumRe.Match(raw.Trim());
        if (!m.Success)
            return false;
        name = m.Groups[1].Value;
        index = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        return name.StartsWith(prefix, StringComparison.Ordinal);
    }

    static bool TryYaw(string raw, out int yaw)
    {
        yaw = 0;
        if (string.IsNullOrEmpty(raw))
            return false;
        Match m = Regex.Match(raw, @"Yaw\s*=\s*(-?\d+)", RegexOptions.IgnoreCase);
        if (!m.Success)
            return false;
        yaw = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        return true;
    }

    static bool TryInt(Dictionary<string, string> props, string key, out int value)
    {
        value = 0;
        return props.TryGetValue(key, out string raw) &&
               int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    static bool TryFloat(Dictionary<string, string> props, string key, out float value)
    {
        value = 0f;
        return props.TryGetValue(key, out string raw) &&
               float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    // The props dump stores only non-default tags, so an absent key means the
    // official class default (Engine.u/*.uc defaultproperties). A key that is
    // present but unparseable is corrupt data and stays a loud error.
    static float PropFloat(Ctx ctx, Dictionary<string, string> props, string op, string key, float fallback)
    {
        if (!props.TryGetValue(key, out string raw))
            return fallback;
        if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            return value;
        Error(ctx.Eval, ctx.Root, op, "property " + key + " unparseable: " + raw);
        return fallback;
    }

    static int PropOscType(Ctx ctx, Dictionary<string, string> props, string op, string key)
    {
        if (!props.ContainsKey(key))
            return 0; // OT_Pan
        if (TryOscType(props, key, out int type))
            return type;
        Error(ctx.Eval, ctx.Root, op, "property " + key + " unparseable: " + props[key]);
        return 0;
    }

    static bool Bool(Dictionary<string, string> props, string key)
    {
        if (!props.TryGetValue(key, out string raw))
            return false;
        return string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    static bool TryParseUnrealBgraColor(Dictionary<string, string> props, string key, out Color color)
    {
        color = Color.white;
        if (!props.TryGetValue(key, out string raw))
            return false;
        Match match = Regex.Match(raw,
            @"B\s*=\s*(-?\d+)\s*,\s*G\s*=\s*(-?\d+)\s*,\s*R\s*=\s*(-?\d+)\s*,\s*A\s*=\s*(-?\d+)",
            RegexOptions.IgnoreCase);
        if (!match.Success)
            return false;
        color = new Color(
            Byte(int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture)) / 255f,
            Byte(int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)) / 255f,
            Byte(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)) / 255f,
            Byte(int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture)) / 255f);
        return true;
    }

    static bool IsNone(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return true;
        string t = raw.Trim();
        return t.Equals("None", StringComparison.OrdinalIgnoreCase) || t == "none";
    }

    static bool TryGet(IReadOnlyDictionary<string, string> props, string name, out string stored)
    {
        if (props is Dictionary<string, string> dict && dict.Comparer == StringComparer.OrdinalIgnoreCase)
            return dict.TryGetValue(name, out stored);
        foreach (var kv in props)
        {
            if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                stored = kv.Value;
                return true;
            }
        }
        stored = null;
        return false;
    }

    static string Body(string stored)
    {
        if (string.IsNullOrEmpty(stored))
            return "";
        if (stored.IndexOf('=') >= 0)
            return stored;
        if (File.Exists(stored))
            return File.ReadAllText(stored);
        return stored;
    }

    static void Error(Eval eval, string material, string op, string detail)
    {
        string message = "[Ue2Material] material " + (material ?? "") + " op " + op + " " + detail;
        eval.Errors.Add(message);
        Debug.LogError(message);
    }
}
