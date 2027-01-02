#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class L2EffectGeneratorMaterialConfigurator
{

    public const string SpriteShaderName = "L2/Effects/SpriteEmitter";
    public const string MeshShaderName = "L2/Effects/MeshEmitter";
    public const string BeamShaderName = "L2/Effects/BeamEmitter";

    public static Shader ResolveShader(string className)
    {
        if (IsMeshEmitter(className))
            return Shader.Find(MeshShaderName);
        if (IsBeamEmitter(className))
            return Shader.Find(BeamShaderName);
        return Shader.Find(SpriteShaderName);
    }

    public static string Configure(
        Material material,
        UcEmitterDefinition emitter,
        Mesh slotMesh,
        Texture2D textureOverride = null,
        string effectClassName = null,
        string extendsClass = null,
        int meshSlotIndex = 0)
    {
        if (material == null || emitter == null)
            return "material configuration skipped";

        string missingVelocityScaleKeysError = null;
        if (!IsBeamEmitter(emitter.ClassName) &&
            emitter.UseVelocityScale &&
            emitter.VelocityScaleKeys.Count == 0)
        {
            Debug.LogError(
                "[L2EffectGenerator] UseVelocityScale=true but VelocityScale keys are missing for emitter " +
                emitter.EmitterName + " in effect " + (effectClassName ?? "(unknown)"));
            missingVelocityScaleKeysError = "ERROR: missing VelocityScale keys for " + emitter.EmitterName;
        }

        bool isMesh = IsMeshEmitter(emitter.ClassName);
        bool isBeam = IsBeamEmitter(emitter.ClassName);
        Shader shader = ResolveShader(emitter.ClassName);
        if (shader == null)
            return "unified shader is missing";
        if (material.shader == null || material.shader.name != shader.name)
        {
            material.shader = shader;
        }
        // Deferred URP: Geometry queue + UniversalForward never draws unlit meshes.
        material.renderQueue = (int)RenderQueue.Transparent;
        if (L2EffectGeneratorAssetOverrides.TryGetDrawOrder(
                effectClassName, emitter, out var drawOrder))
        {
            material.renderQueue = drawOrder.RenderQueue;
        }

        material.enableInstancing = emitter.MaxParticles > 1;

        ConfigureRenderState(material, emitter);
        ApplyMeshPackageExtras(material, emitter);
        ConfigureCommon(material, emitter, effectClassName, extendsClass);
        if (isMesh)
        {
            ConfigureMesh(material, emitter);
            ConfigureVertMesh(material, emitter);
        }
        else if (isBeam)
            ConfigureBeam(material, emitter);
        else
            ConfigureSprite(material, emitter);

        List<Texture2D> resolvedTextures = ResolveTextures(emitter, slotMesh);
        Texture2D texture = textureOverride ??
                            (resolvedTextures.Count > 0 ? resolvedTextures[0] : null);
        ApplyMainTexture(material, texture);
        ApplyFxMt0005Overrides(material, emitter, ref texture, effectClassName);
        ApplyHighElfSpriteUnitScale(material, emitter, effectClassName);
        bool multiSection = slotMesh != null && slotMesh.subMeshCount > 1;
        bool meshHasSeparateSlots = false;
        if (isMesh && !string.IsNullOrWhiteSpace(emitter.StaticMeshReference))
        {
            meshHasSeparateSlots =
                L2EffectGeneratorViewerImport.EnsureMeshPackageBinding(
                    emitter.StaticMeshReference).SectionCount > 1;
        }

        Texture2D secondTexture = !multiSection &&
                                  !meshHasSeparateSlots &&
                                  resolvedTextures.Count > 1
            ? resolvedTextures[1]
            : null;
        ApplySecondTexture(material, secondTexture);
        ApplyMeshSlotShading(material, emitter, meshSlotIndex);
        ApplyMeshEnvShading(material, emitter);
        // After slot shading: it resets _IgnoreMainTexAlpha on every mesh.
        ApplyHeBrightenUnbakedOpacity(material, emitter, effectClassName);
        // Last: skill tint (Prominence) then mesh-name black-atlas additive (must win).
        ApplyProminenceFlShading(material, emitter, effectClassName, ref texture);
        ApplyBlackAtlasMeshAdditive(material, emitter);

        if (missingVelocityScaleKeysError != null)
        {
            return missingVelocityScaleKeysError;
        }

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        if (texture == null)
            return "unified material configured, texture unresolved";
        return secondTexture != null
            ? "unified material configured, texture=" + texture.name +
              ", second=" + secondTexture.name
            : "unified material configured, texture=" + texture.name;
    }

    static void ConfigureCommon(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName,
        string extendsClass)
    {
        Vector3 offset = emitter.StartLocationOffset;
        if (L2EffectGeneratorAssetOverrides.TryGetStartLocationOffset(
                effectClassName, emitter, out Vector3 offsetOverride))
        {
            offset = offsetOverride;
        }

        Vector3 accel = emitter.Acceleration;
        UcVectorRange velocity = emitter.StartVelocityRange;
        if (L2EffectGeneratorAssetOverrides.ShouldAlignActorXWithProjectileFlight(
                effectClassName, extendsClass, emitter))
        {
            offset.x = -offset.x;
            accel.x = -accel.x;
            velocity.X = new UcRange(
                -velocity.X.Max, -velocity.X.Min);
            Debug.Log(
                "[L2EffectGenerator] " + effectClassName + "/" + emitter.EmitterName +
                " extends " + extendsClass +
                ": aligned actor X to projectile flight (LookRotation * +90).");
        }

        emitter.ResolveLifetimeRange(out float lifetimeMin, out float lifetimeMax);
        SetVector(material, "_LifetimeRange", RangeVector(lifetimeMin, lifetimeMax));
        if (emitter.HasInferredLifetimeFromFades())
        {
            Debug.Log(
                "[L2EffectGenerator] " + (effectClassName ?? "?") + "/" + emitter.EmitterName +
                ": no LifetimeRange in UC; inferred " +
                lifetimeMax.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                "s from FadeInEnd=" +
                emitter.FadeInEndTime.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " FadeOutStart=" +
                emitter.FadeOutStartTime.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                ".");
        }
        // EffectPart._startDelay owns the UC emitter delay. Keep the shader
        // range at zero so the unified shader consumes its TLS draw without
        // applying the same delay a second time.
        SetVector(material, "_InitialDelayRange", RangeVector(0f, 0f));
        SetVector(material, "_StartLocationOffsetUc", new Vector4(
            offset.x, offset.y, offset.z, 0f));
        SetVectorRange(material, "_StartLocationRange", emitter.StartLocationRange);
        SetVectorRange(material, "_StartVelocityRange", velocity);
        SetVector(material, "_AccelerationUc", new Vector4(
            accel.x, accel.y, accel.z, 0f));
        SetVector(material, "_VelocityLossRangeUc", new Vector4(
            emitter.VelocityLossRange.X.Max,
            emitter.VelocityLossRange.Y.Max,
            emitter.VelocityLossRange.Z.Max,
            0f));
        ApplyStartLocationShapeToMaterial(material, emitter, effectClassName);
        ConfigureRevolution(material, emitter);
        if (!IsBeamEmitter(emitter.ClassName))
        {
            SetFloat(
                material,
                "_CoordinateSystem",
                emitter.ResolveNativeCoordinateSystem());
            SetFloat(
                material,
                "_IndependentSprayAccel",
                emitter.IndependentSprayAccel ? 1f : 0f);
            SetVector(material, "_MaxAbsVelocityUc", new Vector4(
                emitter.MaxAbsVelocity.x,
                emitter.MaxAbsVelocity.y,
                emitter.MaxAbsVelocity.z,
                0f));
            ConfigureVectorScaleKeys(
                material,
                "_VelocityScale",
                emitter.UseVelocityScale,
                emitter.VelocityScaleRepeats,
                emitter.VelocityScaleKeys);
            ConfigureVectorScaleKeys(
                material,
                "_RevolutionScale",
                emitter.UseRevolutionScale,
                emitter.RevolutionScaleRepeats,
                emitter.RevolutionScaleKeys);
        }

        SetFloat(
            material,
            "_ColorFadeAlphaBlend",
            string.Equals(L2EffectUcEmitterParser.NormalizeDrawStyle(emitter.DrawStyle), "PTDS_AlphaBlend", StringComparison.OrdinalIgnoreCase)
                ? 1f
                : 0f);
        SetFloat(material, "_FadeIn", emitter.FadeIn ? 1f : 0f);
        SetFloat(material, "_FadeInEndTime", emitter.FadeInEndTime);
        SetFloat(material, "_FadeOut", emitter.FadeOut ? 1f : 0f);
        SetFloat(material, "_Fadeout", emitter.FadeOut ? 1f : 0f);
        SetFloat(material, "_FadeOutStartTime", emitter.FadeOutStartTime);
        SetFloat(material, "_FadeoutStartTime", emitter.FadeOutStartTime);
        SetFloat(material, "_Opacity", emitter.Opacity);
        SetFloat(material, "_ColorScaleRepeats", emitter.ColorScaleRepeats);
        SetFloat(material, "_ColorScaleParam", emitter.ColorScaleRepeats);
        SetColorMultiplier(material, emitter, effectClassName);
        ConfigureColorKeys(material, emitter, effectClassName);
        ConfigureSizeKeys(material, emitter);
    }

    static void ConfigureMesh(
        Material material,
        UcEmitterDefinition emitter)
    {
        SetFloat(material, "_SpawnMode", 2f);
        SetFloat(material, "_PtvdMode", ResolvePtvdMode(emitter.GetVelocityDirectionFrom));
        SetFloat(material, "_MotionMode", ResolveMotionMode(emitter));
        float transformMode =
            string.Equals(L2EffectUcEmitterParser.NormalizeUseRotationFrom(emitter.UseRotationFrom), "PTRS_Actor", StringComparison.OrdinalIgnoreCase)
                ? 1f
                : 0f;
        SetFloat(material, "_TransformMode", transformMode);
        Debug.Assert(
            Mathf.Abs(material.GetFloat("_TransformMode") - transformMode) < 1e-5f,
            "[L2EffectGenerator] ConfigureMesh _TransformMode mismatch for " + emitter.EmitterName +
            " (UC UseRotationFrom=" + emitter.UseRotationFrom + ")");
        SetFloat(material, "_OffsetSource", 0f);
        SetFloat(material, "_SizeMode", emitter.UniformSize ? 0f : 2f);
        SetFloat(material, "_SpinSpsMode", 1f);
        SetFloat(material, "_SpinParticles", emitter.SpinParticles ? 1f : 0f);
        SetFloat(material, "_ExpandShaderBounds", emitter.MaxParticles <= 1 ? 1f : 0f);

        SetVector(material, "_PolarThetaRangeUc", RangeVector(
            emitter.StartLocationPolarRange.X.Min, emitter.StartLocationPolarRange.X.Max));
        SetVector(material, "_PolarPhiRangeUc", RangeVector(
            emitter.StartLocationPolarRange.Y.Min, emitter.StartLocationPolarRange.Y.Max));
        SetVector(material, "_PolarRadiusRangeUc", RangeVector(
            emitter.StartLocationPolarRange.Z.Min, emitter.StartLocationPolarRange.Z.Max));

        SetVectorRange(material, "_StartSizeRange", emitter.StartSizeRange);
        SetVector(material, "_StartSizeRange",
            RangeVector(emitter.StartSizeRange.X.Min, emitter.StartSizeRange.X.Max));
        SetFloat(material, "_StartSize",
            Midpoint(emitter.StartSizeRange.X));
        SetFloat(material, "_StartSizeXY",
            Midpoint(emitter.StartSizeRange.X));
        SetVector(material, "_StartSizeZRange",
            RangeVector(emitter.StartSizeRange.Z.Min, emitter.StartSizeRange.Z.Max));
        UcRange spinYaw = emitter.StartSpinRange.X;
        UcRange spinPitch = emitter.StartSpinRange.Y;
        UcRange spinRoll = emitter.StartSpinRange.Z;
        if (L2EffectGeneratorAssetOverrides.TryGetImpactDiscSpinRemap(
                emitter,
                out UcRange remapYaw,
                out UcRange remapPitch,
                out UcRange remapRoll))
        {
            spinYaw = remapYaw;
            spinPitch = remapPitch;
            spinRoll = remapRoll;
        }
        else if (L2EffectGeneratorAssetOverrides.TryGetElfSwordMeshUprightSpinRemap(
                     emitter,
                     out remapYaw,
                     out remapPitch,
                     out remapRoll))
        {
            spinYaw = remapYaw;
            spinPitch = remapPitch;
            spinRoll = remapRoll;
        }

        SetVector(material, "_StartSpinYawRangeUc", RangeVector(
            spinYaw.Min, spinYaw.Max));
        SetVector(material, "_StartSpinPitchRangeUc", RangeVector(
            spinPitch.Min, spinPitch.Max));
        SetVector(material, "_StartSpinRollRangeUc", RangeVector(
            spinRoll.Min, spinRoll.Max));
        SetVector(material, "_SpsYawRangeUc", RangeVector(
            emitter.SpinsPerSecondRange.X.Min, emitter.SpinsPerSecondRange.X.Max));
        SetVector(material, "_SpsPitchRangeUc", RangeVector(
            emitter.SpinsPerSecondRange.Y.Min, emitter.SpinsPerSecondRange.Y.Max));
        SetVector(material, "_SpsRollRangeUc", RangeVector(
            emitter.SpinsPerSecondRange.Z.Min, emitter.SpinsPerSecondRange.Z.Max));
        SetVector(material, "_SpsYawPitchRollUc", new Vector4(
            Midpoint(emitter.SpinsPerSecondRange.X),
            Midpoint(emitter.SpinsPerSecondRange.Y),
            Midpoint(emitter.SpinsPerSecondRange.Z),
            0f));
        SetVector(material, "_SpinCCWorCW", new Vector4(
            emitter.SpinCcwOrCw.x,
            emitter.SpinCcwOrCw.y,
            emitter.SpinCcwOrCw.z,
            0f));
    }

    const string VertMeshBankFolder =
        "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes";

    public static L2VertMeshFrameBank TryLoadVertMeshFrameBank(string meshName)
    {
        if (string.IsNullOrWhiteSpace(meshName))
        {
            return null;
        }

        string directPath = VertMeshBankFolder + "/" + meshName + "_frames/" +
            meshName + "_VertMeshFrameBank.asset";
        L2VertMeshFrameBank bank = AssetDatabase.LoadAssetAtPath<L2VertMeshFrameBank>(directPath);
        if (bank != null)
        {
            return bank;
        }

        string[] guids = AssetDatabase.FindAssets("t:L2VertMeshFrameBank", new[] { VertMeshBankFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            L2VertMeshFrameBank candidate = AssetDatabase.LoadAssetAtPath<L2VertMeshFrameBank>(path);
            if (candidate == null)
            {
                continue;
            }

            if (string.Equals(candidate.sequenceName, meshName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(candidate.name, meshName + "_VertMeshFrameBank", StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    static void ConfigureVertMesh(
        Material material,
        UcEmitterDefinition emitter)
    {
        if (material == null)
        {
            return;
        }

        if (emitter == null ||
            !string.Equals(emitter.ClassName, "VertMeshEmitter", StringComparison.OrdinalIgnoreCase))
        {
            SetFloat(material, "_VertMeshAnimEnable", 0f);
            return;
        }

        string meshName = L2EffectGeneratorAssetOverrides.GetUcObjectName(emitter.StaticMeshReference);
        L2VertMeshFrameBank bank = TryLoadVertMeshFrameBank(meshName);
        if (bank == null || bank.framePositionTex == null || bank.frameCount <= 0)
        {
            SetFloat(material, "_VertMeshAnimEnable", 0f);
            Debug.LogError(
                "[L2EffectGenerator] VertMeshEmitter '" + emitter.EmitterName +
                "' references VertMesh '" + meshName +
                "' but no L2VertMeshFrameBank was found under " + VertMeshBankFolder +
                " — GetFrame anim disabled.");
            return;
        }

        SetFloat(material, "_VertMeshAnimEnable", 1f);
        SetFloat(material, "_VertMeshFrameCount", bank.frameCount);
        SetFloat(material, "_VertMeshSeqRate", bank.sequenceRate > 0f ? bank.sequenceRate : 30f);
        // Interlude VertMesh frame banks store raw UE2 UU matching L2Fx_UcPositionToUnityMeters (K=1.0).
        float calibK = bank.worldCalibration > 0f ? bank.worldCalibration : 1f;
        SetFloat(material, "_L2FxWorldCalibration", calibK);
        // Vertex animation expands far past imported frame0 AABB.
        SetFloat(material, "_ExpandShaderBounds", 1f);

        // UE2 VertMeshEmitter defaults: UseMeshBlendMode=true, RenderTwoSided=true.
        // When UseMeshBlendMode is active, blend mode comes from the mesh's own UE2 material
        // (e.g. WaterTexture Diffuse+Opacity -> SrcAlpha/OneMinusSrcAlpha) rather than DrawStyle.
        if (emitter.UseMeshBlendMode && bank.meshAlphaBlend)
        {
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_ZWrite", 0f);
            if (material.HasProperty("_ColorFadeAlphaBlend"))
            {
                SetFloat(material, "_ColorFadeAlphaBlend", 1f);
            }
        }

        bool cullOff = emitter.RenderTwoSided || (emitter.UseMeshBlendMode && bank.meshTwoSided);
        SetFloat(material, "_Cull", cullOff ? (float)CullMode.Off : (float)CullMode.Back);
        if (material.HasProperty("_VertMeshFramePosTex"))
        {
            material.SetTexture("_VertMeshFramePosTex", bank.framePositionTex);
        }
    }

    static void ConfigureSprite(
        Material material,
        UcEmitterDefinition emitter)
    {
        SetFloat(material, "_SpawnMode", 3f);
        SetFloat(material, "_MotionMode", ResolveMotionMode(emitter));
        SetFloat(material, "_OrientationMode", ResolveSpriteOrientationMode(emitter));
        SetFloat(material, "_PtvdMode", ResolvePtvdMode(emitter.GetVelocityDirectionFrom));
        SetFloat(material, "_SizeMode", emitter.UniformSize ? 0f : 1f);
        SetFloat(material, "_SpinMode", emitter.SpinParticles ? 1f : 0f);
        SetFloat(material, "_FlipbookMode", ResolveFlipbookMode(emitter));
        SetFloat(material, "_ColorFadeAlphaBlend",
            string.Equals(L2EffectUcEmitterParser.NormalizeDrawStyle(emitter.DrawStyle), "PTDS_AlphaBlend", StringComparison.OrdinalIgnoreCase)
                ? 1f
                : 0f);

        SetVector(material, "_PolarThetaRangeUc", RangeVector(
            emitter.StartLocationPolarRange.X.Min, emitter.StartLocationPolarRange.X.Max));
        SetVector(material, "_PolarPhiRangeUc", RangeVector(
            emitter.StartLocationPolarRange.Y.Min, emitter.StartLocationPolarRange.Y.Max));
        SetVector(material, "_PolarRadiusRangeUc", RangeVector(
            emitter.StartLocationPolarRange.Z.Min, emitter.StartLocationPolarRange.Z.Max));
        SetVector(material, "_SizeRange", RangeVector(
            emitter.StartSizeRange.X.Min, emitter.StartSizeRange.X.Max));
        SetVectorRange(material, "_SizeRange", emitter.StartSizeRange);
        SetVector(material, "_SpriteSpinStartRangeUc", RangeVector(
            emitter.StartSpinRange.X.Min, emitter.StartSpinRange.X.Max));
        SetVector(material, "_SpriteSpinSpsRangeUc", RangeVector(
            emitter.SpinsPerSecondRange.X.Min, emitter.SpinsPerSecondRange.X.Max));
        SetVector(material, "_SpriteSpinCcwOrCw", new Vector4(
            emitter.SpinCcwOrCw.x,
            emitter.SpinCcwOrCw.y,
            emitter.SpinCcwOrCw.z,
            0f));

        ResolveSubdivisionRange(emitter, out int subdivStart, out int subdivEnd);
        SetFloat(material, "_TextureUSubdivisions", Math.Max(1, emitter.TextureUSubdivisions));
        SetFloat(material, "_TextureVSubdivisions", Math.Max(1, emitter.TextureVSubdivisions));
        SetFloat(material, "_SubdivisionStart", subdivStart);
        SetFloat(material, "_SubdivisionEnd", subdivEnd);
        SetFloat(material, "_StaticSubdivision", subdivStart);
        if (L2EffectGeneratorAssetOverrides.TryGetFxMt0054Uv44Cell2(
                emitter, out _, out _, out _))
        {
            SetFloat(material, "_FlipbookMode", 0f);
            SetFloat(material, "_StaticSubdivision", 2f);
        }

        float orientation = ResolveSpriteOrientationMode(emitter);
        if (orientation > 1.5f && orientation < 2.5f)
        {
            Vector3 ue = emitter.HasProjectionNormal
                ? emitter.ProjectionNormal
                : new Vector3(0f, 0f, 1f);
            if (ue.sqrMagnitude > 1e-8f)
            {
                ue.Normalize();
            }
            else
            {
                ue = new Vector3(0f, 0f, 1f);
            }

            Vector3 unity = new Vector3(ue.x, ue.z, ue.y);
            SetVector(material, "_SurfaceNormals", new Vector4(unity.x, unity.y, unity.z, 0f));
        }
    }

    static void ConfigureBeam(
        Material material,
        UcEmitterDefinition emitter)
    {
        SetFloat(material, "_L2FxWorldCalibration", 1.4f);
        SetFloat(material, "_BeamEndpointMode", ResolveBeamEndpointMode(emitter.DetermineEndPointBy));
        SetFloat(material, "_OpacityRatio", 1f);
        SetVector(material, "_SizeRange", RangeVector(
            emitter.StartSizeRange.X.Min, emitter.StartSizeRange.X.Max));
        SetVector(material, "_PolarThetaRangeUc", RangeVector(
            emitter.StartLocationPolarRange.X.Min, emitter.StartLocationPolarRange.X.Max));
        SetVector(material, "_PolarPhiRangeUc", RangeVector(
            emitter.StartLocationPolarRange.Y.Min, emitter.StartLocationPolarRange.Y.Max));
        SetVector(material, "_PolarRadiusRangeUc", RangeVector(
            emitter.StartLocationPolarRange.Z.Min, emitter.StartLocationPolarRange.Z.Max));
        SetVector(material, "_BeamEndOffsetXUc", RangeVector(
            emitter.BeamEndOffset.X.Min, emitter.BeamEndOffset.X.Max));
        SetVector(material, "_BeamEndOffsetYUc", RangeVector(
            emitter.BeamEndOffset.Y.Min, emitter.BeamEndOffset.Y.Max));
        SetVector(material, "_BeamEndOffsetZUc", RangeVector(
            emitter.BeamEndOffset.Z.Min, emitter.BeamEndOffset.Z.Max));
    }

    /// <summary>
    /// Final blend on committed effect materials: DrawStyle base plus VertMesh UseMeshBlendMode override.
    /// </summary>
    public static void ResolveCommittedBlendForAudit(
        UcEmitterDefinition emitter,
        out float src,
        out float dst,
        out float zWrite,
        out float colorFadeAlphaBlend)
    {
        ResolveDrawStyleBlend(emitter.DrawStyle, out BlendMode srcMode, out BlendMode dstMode, out bool zw);
        src = (float)srcMode;
        dst = (float)dstMode;
        zWrite = zw ? 1f : 0f;
        colorFadeAlphaBlend = string.Equals(
            L2EffectUcEmitterParser.NormalizeDrawStyle(emitter.DrawStyle),
            "PTDS_AlphaBlend",
            StringComparison.OrdinalIgnoreCase)
            ? 1f
            : 0f;

        if (emitter == null
            || !string.Equals(emitter.ClassName, "VertMeshEmitter", StringComparison.OrdinalIgnoreCase)
            || !emitter.UseMeshBlendMode)
        {
            return;
        }

        string meshName = L2EffectGeneratorAssetOverrides.GetUcObjectName(emitter.StaticMeshReference);
        L2VertMeshFrameBank bank = TryLoadVertMeshFrameBank(meshName);
        if (bank == null || !bank.meshAlphaBlend)
        {
            return;
        }

        src = (float)BlendMode.SrcAlpha;
        dst = (float)BlendMode.OneMinusSrcAlpha;
        zWrite = 0f;
        colorFadeAlphaBlend = 1f;
    }

    static void ConfigureRenderState(
        Material material,
        UcEmitterDefinition emitter)
    {
        ResolveDrawStyleBlend(emitter.DrawStyle, out BlendMode src, out BlendMode dst, out bool zWrite);
        SetFloat(material, "_SrcBlend", (float)src);
        SetFloat(material, "_DstBlend", (float)dst);
        SetFloat(material, "_ZWrite", zWrite ? 1f : 0f);
        bool cullOff = !IsMeshEmitter(emitter.ClassName) || emitter.RenderTwoSided;
        SetFloat(material, "_Cull", cullOff ? (float)CullMode.Off : (float)CullMode.Back);
    }

    static void ResolveDrawStyleBlend(
        string drawStyleRaw,
        out BlendMode src,
        out BlendMode dst,
        out bool zWrite)
    {
        src = BlendMode.One;
        dst = BlendMode.One;
        zWrite = false;
        string drawStyle = L2EffectUcEmitterParser.NormalizeDrawStyle(drawStyleRaw);
        if (string.Equals(drawStyle, "PTDS_Regular", StringComparison.OrdinalIgnoreCase))
        {
            src = BlendMode.One;
            dst = BlendMode.Zero;
            zWrite = true;
        }
        else if (string.Equals(drawStyle, "PTDS_AlphaBlend", StringComparison.OrdinalIgnoreCase))
        {
            src = BlendMode.SrcAlpha;
            dst = BlendMode.OneMinusSrcAlpha;
        }
        else if (string.Equals(drawStyle, "PTDS_Modulated", StringComparison.OrdinalIgnoreCase))
        {
            src = BlendMode.DstColor;
            dst = BlendMode.SrcColor;
        }
        else if (string.Equals(
                     drawStyle,
                     "PTDS_AlphaModulate_MightNotFogCorrectly",
                     StringComparison.OrdinalIgnoreCase))
        {
            src = BlendMode.One;
            dst = BlendMode.OneMinusSrcAlpha;
        }
        else if (string.Equals(drawStyle, "PTDS_Darken", StringComparison.OrdinalIgnoreCase))
        {
            src = BlendMode.Zero;
            dst = BlendMode.OneMinusSrcColor;
        }
        else if (string.Equals(drawStyle, "PTDS_Brighten", StringComparison.OrdinalIgnoreCase))
        {
            // Live D3D: Src=ONE Dest=INVSRCCOLOR (see L2FxPTDS_DrawStyle.hlsl).
            src = BlendMode.One;
            dst = BlendMode.OneMinusSrcColor;
        }
        else if (string.Equals(drawStyle, "PTDS_Translucent", StringComparison.OrdinalIgnoreCase))
        {
            src = BlendMode.One;
            dst = BlendMode.One;
        }
    }

    static void ApplyMeshPackageExtras(
        Material material,
        UcEmitterDefinition emitter)
    {
        if (material == null ||
            emitter == null ||
            !IsMeshEmitter(emitter.ClassName) ||
            string.IsNullOrWhiteSpace(emitter.StaticMeshReference))
        {
            return;
        }

        if (!L2EffectGeneratorViewerImport.TryGetMeshPackageExtras(
                emitter.StaticMeshReference,
                out bool twoSided,
                out _))
        {
            return;
        }

        if (twoSided || emitter.RenderTwoSided)
        {
            SetFloat(material, "_Cull", (float)CullMode.Off);
        }
    }

    static void ApplyMeshEnvShading(Material material, UcEmitterDefinition emitter)
    {
        if (material == null || emitter == null || !IsMeshEmitter(emitter.ClassName) ||
            string.IsNullOrWhiteSpace(emitter.StaticMeshReference))
        {
            return;
        }

        SetFloat(material, "_HasEnv", 0f);
        SetFloat(material, "_HasSelfIllumEnv", 0f);
        SetFloat(material, "_ModulateSpecular2X", 0f);
        SetFloat(material, "_EnvMapType", -1f);
        SetFloat(material, "_SelfIllumEnvMapType", -1f);

        L2EffectMeshPackageBinding binding =
            L2EffectGeneratorViewerImport.EnsureMeshPackageBinding(emitter.StaticMeshReference);
        if (!binding.HasSpecularEnv && !binding.HasSelfIllumEnv)
        {
            return;
        }

        if (binding.HasSpecularEnv)
        {
            Texture2D env = ResolveMeshEnvTexture(binding.SpecularEnvTextureName);
            if (env == null)
            {
                Debug.LogError(
                    "[L2EffectGenerator] mesh env texture missing for " +
                    emitter.StaticMeshReference + ": " + binding.SpecularEnvTextureName);
            }
            else
            {
                SetTexture(material, "_EnvMap", env);
                SetFloat(material, "_HasEnv", 1f);
                SetFloat(material, "_EnvMapType", binding.SpecularEnvMapType);
                SetFloat(material, "_ModulateSpecular2X", binding.ModulateSpecular2X ? 1f : 0f);
            }
        }

        if (binding.HasSelfIllumEnv)
        {
            string emitName = binding.SelfIllumEnvTextureName;
            if (binding.HasSpecularEnv &&
                string.Equals(emitName, binding.SpecularEnvTextureName, StringComparison.OrdinalIgnoreCase))
            {
                SetFloat(material, "_HasSelfIllumEnv", 1f);
                SetFloat(material, "_SelfIllumEnvMapType", binding.SelfIllumEnvMapType);
            }
            else
            {
                Texture2D emitEnv = ResolveMeshEnvTexture(emitName);
                if (emitEnv == null)
                {
                    Debug.LogError(
                        "[L2EffectGenerator] mesh self-illum env texture missing for " +
                        emitter.StaticMeshReference + ": " + emitName);
                }
                else
                {
                    SetTexture(material, "_SelfIllumEnvMap", emitEnv);
                    SetFloat(material, "_HasSelfIllumEnv", 1f);
                    SetFloat(material, "_SelfIllumEnvMapType", binding.SelfIllumEnvMapType);
                }
            }
        }
    }

    static Texture2D ResolveMeshEnvTexture(string shortName)
    {
        if (string.IsNullOrEmpty(shortName))
        {
            return null;
        }

        Texture2D texture = L2EffectImportUtil.LoadImportedTexture(shortName);
        if (texture != null)
        {
            return texture;
        }

        string[] candidates =
        {
            "Assets/Resources/Data/SysTextures/GoldCubes/" + shortName + ".png",
            "Assets/Resources/Data/SysTextures/LineageEffectsTextures/" + shortName + ".png",
            L2EffectPackageRoots.TextureDestFolder + "/" + shortName + ".png",
        };
        for (int i = 0; i < candidates.Length; i++)
        {
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(candidates[i]);
            if (texture != null)
            {
                return texture;
            }
        }

        return L2EffectGeneratorViewerImport.TryImportTexture(shortName);
    }

    static void ApplyMeshSlotShading(
        Material material,
        UcEmitterDefinition emitter,
        int meshSlotIndex)
    {
        if (material == null || emitter == null || !IsMeshEmitter(emitter.ClassName))
        {
            return;
        }

        SetFloat(material, "_IgnoreMainTexAlpha", 0f);
        SetColor(material, "_TextureFactor", Color.white);
        SetFloat(material, "_TextureContrast", 1f);
        SetFloat(material, "_TextureFloor", 0f);
        if (!L2EffectGeneratorAssetOverrides.TryGetMeshSlotShading(
                emitter.StaticMeshReference,
                meshSlotIndex,
                out var shading))
        {
            return;
        }

        if (shading.IgnoreMainTexAlpha)
        {
            SetFloat(material, "_IgnoreMainTexAlpha", 1f);
        }

        if (shading.CullOff)
        {
            SetFloat(material, "_Cull", (float)CullMode.Off);
        }

        if (shading.HasTexturePaint)
        {
            SetColor(material, "_TextureFactor", shading.TextureFactor);
            SetFloat(material, "_TextureContrast", shading.TextureContrast);
            SetFloat(material, "_TextureFloor", shading.TextureFloor);
        }
    }

    static bool IsWeaponEnchantCuEffect(string effectClassName)
    {
        if (string.IsNullOrEmpty(effectClassName) || effectClassName.Length != 6)
        {
            return false;
        }

        if (!effectClassName.StartsWith("c_u00", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        char last = effectClassName[5];
        return last >= '0' && last <= '8';
    }

    static void ConfigureColorKeys(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName)
    {
        var keys = new List<UcColorScaleKey>(emitter.ColorScaleKeys);
        keys.Sort((a, b) => a.Index.CompareTo(b.Index));
        if (keys.Count == 0)
        {
            keys.Add(new UcColorScaleKey
            {
                Index = 0,
                RelativeTime = 0f,
                Color = Color.white
            });
        }

        int capacity = IsMeshEmitter(emitter.ClassName)
            ? 6
            : (IsBeamEmitter(emitter.ClassName) ? 3 : 4);
        // UParticleEmitter: ColorScale is skipped unless UseColorScale=True.
        // SpriteEmitter30 Aura dumps keys black→white→black + Repeats=100 without
        // the flag; applying them makes additive fire spend most of life at RGB=0.
        // Retail lineageeffect.u c_u000..c_u008 weapon-enchant emitters always carry
        // ColorScale keys (teal→white→orange) without a UseColorScale property.
        bool applyColorScale = emitter.UseColorScale ||
                               (IsWeaponEnchantCuEffect(effectClassName) && keys.Count > 0);
        int count = applyColorScale ? Math.Min(keys.Count, capacity) : 0;
        SetFloat(material, "_ColorScaleCount", count);
        for (int i = 0; i < capacity; i++)
        {
            if (count == 0)
            {
                SetColor(material, "_ColorKey" + i, Color.white);
                if (i > 0)
                    SetFloat(material, "_ColorKey" + i + "Time", 1f);
                continue;
            }

            UcColorScaleKey key = keys[Math.Min(i, count - 1)];
            SetColor(material, "_ColorKey" + i, key.Color);
            if (i > 0)
                SetFloat(material, "_ColorKey" + i + "Time", key.RelativeTime);
        }
    }

    static void ConfigureSizeKeys(
        Material material,
        UcEmitterDefinition emitter)
    {
        var keys = new List<UcSizeScaleKey>(emitter.SizeScaleKeys);
        keys.Sort((a, b) => a.Index.CompareTo(b.Index));
        if (keys.Count == 0)
        {
            keys.Add(new UcSizeScaleKey
            {
                Index = 0,
                RelativeTime = 0f,
                RelativeSize = 1f
            });
        }

        int maxKeys = material.HasProperty("_SizeKey7") ? 8 : 5;
        int count = Math.Min(keys.Count, maxKeys);
        SetFloat(material, "_UseSizeScale", emitter.UseSizeScale ? 1f : 0f);
        SetFloat(material, "_SizeScaleRepeats", emitter.SizeScaleRepeats);
        SetFloat(material, "_SizeScaleCount", count);
        SetFloat(material, "_SizeKeyCount", count);
        for (int i = 0; i < maxKeys; i++)
        {
            UcSizeScaleKey key = keys[Math.Min(i, count - 1)];
            SetVector(material, "_SizeKey" + i,
                new Vector4(key.RelativeTime, key.RelativeSize, 0f, 0f));
        }
    }

    public static List<Texture2D> ResolveTextures(UcEmitterDefinition emitter, Mesh slotMesh)
    {
        return L2EffectTextureResolver.Resolve(emitter, slotMesh);
    }

    public static List<Texture2D> ResolveTextures(string textureReference, Mesh slotMesh)
    {
        return L2EffectTextureResolver.Resolve(textureReference, slotMesh);
    }

    public static List<Texture2D> ResolveTextures(
        string textureReference,
        Mesh slotMesh,
        UcEmitterDefinition emitter)
    {
        return L2EffectTextureResolver.Resolve(textureReference, slotMesh, emitter);
    }

    static void ApplyMainTexture(Material material, Texture2D texture)
    {
        if (material == null)
            return;

        if (texture == null)
        {
            // Do not keep a stale or default binding (shows as "Font Texture").
            string[] properties = { "_MainTex", "_MainTexture", "_BaseMap" };
            for (int i = 0; i < properties.Length; i++)
            {
                if (material.HasProperty(properties[i]))
                    material.SetTexture(properties[i], null);
            }

            return;
        }

        material.SetTexture("_MainTex", texture);
        material.SetTexture("_MainTexture", texture);
        material.SetTexture("_BaseMap", texture);
        material.mainTexture = texture;
    }

    static void ApplyHighElfSpriteUnitScale(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName)
    {
        if (material == null || emitter == null || IsMeshEmitter(emitter.ClassName) ||
            IsBeamEmitter(emitter.ClassName))
        {
            return;
        }

        if (!L2EffectGeneratorAssetOverrides.TryGetHighElfSpriteUnitScale(
                effectClassName, out float heScale))
        {
            return;
        }

        SetFloat(material, "_L2FxWorldCalibration", 1.1f);
        SetFloat(material, "_L2FxHeUnitScaleEnable", 1f);
        SetFloat(material, "_L2FxHeUnitScale", heScale);
    }

    /// <summary>
    /// Black-atlas impact/fire meshes (shockwave / spark / slash / …): force
    /// additive One/One. Brighten (One/InvSrcColor) turns black cells into
    /// silhouettes. Policy is mesh-name based (not per-skill).
    /// </summary>
    static void ApplyBlackAtlasMeshAdditive(
        Material material,
        UcEmitterDefinition emitter)
    {
        if (!L2EffectGeneratorAssetOverrides.TryGetBlackAtlasMeshAdditive(emitter))
        {
            return;
        }

        // One=1 / One=1. Ignore atlas alpha so RGB black stays invisible.
        SetFloat(material, "_SrcBlend", 1f);
        SetFloat(material, "_DstBlend", 1f);
        SetFloat(material, "_IgnoreMainTexAlpha", 1f);
        SetFloat(material, "_ZWrite", 0f);
    }

    /// <summary>
    /// Prominence flight ball: Main_storm uses pale fx_m_t1043 + Brighten; Grow is a
    /// large PTDU_Normal fx_m_t0105 plate (flattened disc). Tame wash with rgbBoost
    /// only — keep PTDU_Normal orientation for the Interlude-shaped ball.
    /// </summary>
    static void ApplyProminenceFlShading(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName,
        ref Texture2D currentTexture)
    {
        if (!L2EffectGeneratorAssetOverrides.TryGetProminenceFlShading(
                effectClassName,
                emitter,
                out float rgbBoost,
                out bool forceBillboard,
                out bool forceBrightenBlend,
                out Color textureFactor,
                out bool hasTextureFactor))
        {
            return;
        }

        if (forceBrightenBlend)
        {
            // UnityEngine.Rendering.BlendMode: One=1, OneMinusSrcColor=6 (D3DBLEND_INVSRCCOLOR).
            SetFloat(material, "_SrcBlend", (float)BlendMode.One);
            SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcColor);
        }

        if (forceBillboard)
        {
            SetFloat(material, "_OrientationMode", 0f);
        }

        if (hasTextureFactor)
        {
            SetColor(material, "_TextureFactor", textureFactor);
            // Sprite emitter may not sample _TextureFactor; bake tint into ColorMul.
            SetColor(material, "_ColorMulMin", textureFactor);
            SetColor(material, "_ColorMulMax", textureFactor);
            SetFloat(material, "_Opacity", 0.38f);
        }

        L2EffectImportUtil.EnsureSrgbOff(currentTexture);
        SetFloat(material, "_RgbBoost", rgbBoost);
        SetFloat(material, "_L2SpriteColorGammaToLinear", 0f);
    }

    static void ApplyHeBrightenUnbakedOpacity(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName)
    {
        if (!L2EffectGeneratorAssetOverrides.TryGetHeBrightenUnbakedOpacity(
                effectClassName,
                emitter,
                out float opacity,
                out bool ignoreMainTexAlpha))
        {
            return;
        }

        SetFloat(material, "_Opacity", opacity);
        if (ignoreMainTexAlpha)
        {
            SetFloat(material, "_IgnoreMainTexAlpha", 1f);
        }
    }

    static void ApplyFxMt0005Overrides(
        Material material,
        UcEmitterDefinition emitter,
        ref Texture2D currentTexture,
        string effectClassName)
    {
        if (L2EffectGeneratorAssetOverrides.UsesPassthroughAdditiveColor(effectClassName))
        {
            // d_mon_fire2_ca / d_mon_fire_ta: L2 FF is tex * vertexColor.
            // Texture-name Boost/Gamma (8146 Darken×5, 8138×2, 8115, fire_light02,
            // 3037, 1003, guardnaia) crush or inflate authored UC color.
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", 1f);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 0f);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetFxMt8146PtdsDarken(
                emitter, out float darkenBoost, out float darkenOpacity))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", darkenBoost);
            SetFloat(material, "_Opacity", darkenOpacity);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetFxMt8138PtdsBrighten(
                emitter, out float brightenBoost))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", brightenBoost);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 0f);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetCrossPoisonFxMt8115(
                emitter, currentTexture, out float crossPoisonBoost))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", crossPoisonBoost);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 1f);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetGuardnaiaCenterFxMt8034(
                emitter, currentTexture, out float guardnaiaBoost))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", guardnaiaBoost);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 1f);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetFxEFireLight02(
                emitter, currentTexture, out float fireLightBoost))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", fireLightBoost);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 1f);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetFxMt3037(
                emitter, currentTexture, out float fxMt3037Boost))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", fxMt3037Boost);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 1f);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetFxMt1003(
                emitter, currentTexture, out float fxMt1003Boost))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", fxMt1003Boost);
            return;
        }

        if (L2EffectGeneratorAssetOverrides.TryGetSpriteEmitter33FxMt1018(
                emitter, currentTexture) ||
            L2EffectGeneratorAssetOverrides.TryGetSpriteEmitter30FxMt4009(
                emitter, currentTexture))
        {
            L2EffectImportUtil.EnsureSrgbOff(currentTexture);
            SetFloat(material, "_RgbBoost", 1f);
            SetFloat(material, "_L2SpriteColorGammaToLinear", 0f);
            return;
        }

        ResolveSubdivisionRange(emitter, out int start, out int end);
        bool colorGammaToLinear = false;
        float worldCalibration = 0f;
        if (!L2EffectGeneratorAssetOverrides.TryGetFxMt0005Uv2Cell23(
                emitter, out string texName, out float rgbBoost) &&
            !L2EffectGeneratorAssetOverrides.TryGetFxMt0005StarCell(
                emitter, currentTexture, start, end, out texName, out rgbBoost) &&
            !L2EffectGeneratorAssetOverrides.TryGetFxMt0054Uv44Cell2(
                emitter, out texName, out rgbBoost, out worldCalibration) &&
            !L2EffectGeneratorAssetOverrides.TryGetFxMt0006Uv42LinearTexture(
                emitter, out texName, out rgbBoost, out colorGammaToLinear))
        {
            return;
        }

        Texture2D overrideTex = L2EffectTextureResolver.FindByUcName(texName);
        if (overrideTex != null)
        {
            ApplyMainTexture(material, overrideTex);
            currentTexture = overrideTex;
        }

        SetFloat(material, "_RgbBoost", rgbBoost);
        if (worldCalibration > 0f)
        {
            SetFloat(material, "_L2FxWorldCalibration", worldCalibration);
        }

        if (colorGammaToLinear)
        {
            SetFloat(material, "_L2SpriteColorGammaToLinear", 1f);
        }
    }

    static void ApplySecondTexture(Material material, Texture2D texture)
    {
        if (material == null || !material.HasProperty("_SecondTex"))
            return;

        if (texture == null)
        {
            material.SetTexture("_SecondTex", null);
            if (material.HasProperty("_UseSecondTex"))
                material.SetFloat("_UseSecondTex", 0f);
            material.DisableKeyword("_USE_SECOND_TEX");
            return;
        }

        material.SetTexture("_SecondTex", texture);
        if (material.HasProperty("_UseSecondTex"))
            material.SetFloat("_UseSecondTex", 1f);
        material.EnableKeyword("_USE_SECOND_TEX");
    }

    /// <summary>
    /// Writes <c>_HeLocationShape</c> (0–3) and legacy <c>_FullTlsShape</c> / <c>_UsePolar</c> from UC.
    /// Also applies <c>_SphereRadiusRangeUc</c> when the UC defines it (sphere / All).
    /// </summary>
    public static void ApplyStartLocationShapeToMaterial(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName = null)
    {
        if (material == null || emitter == null)
        {
            return;
        }

        int ordinal = L2EffectStartLocationShapeUtil.Box;
        if (!L2EffectStartLocationShapeUtil.TryResolveHeLocationShapeOrdinal(emitter, out ordinal, out _))
        {
            if (!string.IsNullOrWhiteSpace(emitter.StartLocationShape))
            {
                L2EffectStartLocationShapeUtil.LogUnknownShape(effectClassName, emitter);
            }

            ordinal = L2EffectStartLocationShapeUtil.Box;
        }

        if (ordinal == L2EffectStartLocationShapeUtil.Polar &&
            !L2EffectStartLocationShapeUtil.PolarRadiusIsNonempty(emitter))
        {
            L2EffectStartLocationShapeUtil.LogPolarRadiusMissing(effectClassName, emitter);
        }

        float legacyPolar = L2EffectStartLocationShapeUtil.LegacyPolarTlsFlag(ordinal);
        SetFloat(material, "_HeLocationShape", ordinal);
        if (material.HasProperty("_FullTlsShape"))
        {
            SetFloat(material, "_FullTlsShape", legacyPolar);
        }

        if (material.HasProperty("_UsePolar") &&
            IsBeamEmitter(emitter.ClassName))
        {
            SetFloat(material, "_UsePolar", legacyPolar);
        }

        if (emitter.HasSphereRadiusRange)
        {
            SetVector(material, "_SphereRadiusRangeUc", RangeVector(
                emitter.SphereRadiusRange.Min, emitter.SphereRadiusRange.Max));
        }
    }

    /// <summary>
    /// Writes revolution uniforms from UC (<c>_UseRevolution</c>, center offset, revolutions per second, scale keys).
    /// Idempotent when UC and material are stable.
    /// </summary>
    public static void ApplyRevolutionFieldsToMaterial(Material material, UcEmitterDefinition emitter)
    {
        if (material == null || emitter == null)
        {
            return;
        }

        ConfigureRevolution(material, emitter);
        ConfigureVectorScaleKeys(
            material,
            "_RevolutionScale",
            emitter.UseRevolutionScale,
            emitter.RevolutionScaleRepeats,
            emitter.RevolutionScaleKeys);
    }

    static void ConfigureRevolution(Material material, UcEmitterDefinition emitter)
    {
        SetFloat(material, "_UseRevolution", emitter.UseRevolution ? 1f : 0f);
        SetVectorRange(material, "_RevolutionCenterOffsetRange", emitter.RevolutionCenterOffsetRange);
        SetVectorRange(material, "_RevolutionsPerSecondRange", emitter.RevolutionsPerSecondRange);
    }

    static void ConfigureVectorScaleKeys(
        Material material,
        string propertyPrefix,
        bool enabled,
        float repeats,
        List<UcVectorScaleKey> sourceKeys)
    {
        var keys = new List<UcVectorScaleKey>(sourceKeys);
        keys.Sort((a, b) => a.Index.CompareTo(b.Index));
        if (keys.Count == 0)
        {
            keys.Add(new UcVectorScaleKey
            {
                Index = 0,
                RelativeTime = 0f,
                RelativeValue = Vector3.one
            });
        }

        const int capacity = 7;
        int count = Math.Min(keys.Count, capacity);
        SetFloat(material, "_Use" + propertyPrefix.Substring(1), enabled ? 1f : 0f);
        SetFloat(material, propertyPrefix + "Repeats", repeats);
        SetFloat(material, propertyPrefix + "Count", count);
        for (int i = 0; i < capacity; i++)
        {
            UcVectorScaleKey key = keys[Math.Min(i, count - 1)];
            SetVector(material, propertyPrefix + "Key" + i, new Vector4(
                key.RelativeTime,
                key.RelativeValue.x,
                key.RelativeValue.y,
                key.RelativeValue.z));
        }
    }

    static float ResolveSpriteOrientationMode(UcEmitterDefinition emitter)
    {
        float mode = ResolveOrientationMode(emitter.UseDirectionAs);
        if (mode >= 0.5f)
            return mode;

        if (TryGetHorizontalPolarPhiRing(emitter))
            return 2f;

        return 0f;
    }

    /// <summary>
    /// UE <c>StartLocationPolarRange.Y</c> locked to 90° spawns on the horizontal plane; sprites lie in that plane (PTDU_Normal).
    /// </summary>
    static bool TryGetHorizontalPolarPhiRing(UcEmitterDefinition emitter)
    {
        if (!L2EffectStartLocationShapeUtil.StartLocationPolarRangeIsNonempty(emitter))
            return false;

        UcRange phi = emitter.StartLocationPolarRange.Y;
        return Mathf.Abs(phi.Min - 90f) < 0.05f && Mathf.Abs(phi.Max - 90f) < 0.05f;
    }

    static float ResolveOrientationMode(string useDirectionAs)
    {
        useDirectionAs = L2EffectUcEmitterParser.NormalizeUseDirectionAs(useDirectionAs);
        if (string.Equals(useDirectionAs, "PTDU_Forward", StringComparison.OrdinalIgnoreCase))
            return 3f;
        if (string.Equals(useDirectionAs, "PTDU_Normal", StringComparison.OrdinalIgnoreCase))
            return 2f;
        if (string.Equals(useDirectionAs, "PTDU_Up", StringComparison.OrdinalIgnoreCase))
            return 1f;
        return 0f;
    }

    static float ResolveMotionMode(UcEmitterDefinition emitter)
    {
        if (HasNonZeroRange(emitter.VelocityLossRange))
            return 2f;
        if (emitter.Acceleration.sqrMagnitude > 1e-8f ||
            HasNonZeroRange(emitter.StartVelocityRange))
            return 1f;
        return 0f;
    }

    static float ResolvePtvdMode(string mode)
    {
        mode = L2EffectUcEmitterParser.NormalizeGetVelocityDirectionFrom(mode);
        if (string.Equals(mode, "PTVD_StartPositionAndOwner", StringComparison.OrdinalIgnoreCase))
            return 1f;
        if (string.Equals(mode, "PTVD_OwnerAndStartPosition", StringComparison.OrdinalIgnoreCase))
            return 2f;
        return 0f;
    }

    // UE2 / L2 editor stores a picked atlas cell as a 2-index pair:
    //   SubdivisionStart=4 SubdivisionEnd=3  (reversed)
    //   SubdivisionStart=3 SubdivisionEnd=4  (adjacent)
    // without BlendBetween / UseRandom. L2 samples only the higher cell; the
    // lower index is the unused 0-based sibling. min/max would invent a 2-frame
    // flipbook. Real animations (steam 4..15, BlendBetween) are left intact.
    static void ResolveSubdivisionRange(
        UcEmitterDefinition emitter,
        out int start,
        out int end)
    {
        start = emitter.SubdivisionStart;
        end = emitter.SubdivisionEnd;
        if (L2EffectGeneratorAssetOverrides.TryCorrectFxMt0005Subdivision68(
                emitter, ref start, ref end) ||
            L2EffectGeneratorAssetOverrides.TryCorrectFxMt0005Uv2Cell2(
                emitter, ref start, ref end) ||
            L2EffectGeneratorAssetOverrides.TryCorrectFxMt0054Uv44Cell2(
                emitter, ref start, ref end) ||
            L2EffectGeneratorAssetOverrides.TryCorrectFxMt0006Uv42Cell4(
                emitter, ref start, ref end) ||
            L2EffectGeneratorAssetOverrides.TryCorrectFxMt0000Uv44GlowCell7(
                emitter, ref start, ref end) ||
            L2EffectGeneratorAssetOverrides.TryCorrectFxMt0000Uv44Cell15(
                emitter, ref start, ref end))
        {
            return;
        }

        if (emitter.BlendBetweenSubdivisions)
            return;

        // Random still uses adjacent Start/End pairs as a single picked cell (higher index).
        if (emitter.UseRandomSubdivision)
        {
            if (end == start + 1)
                start = end;
            return;
        }

        if (end < start)
            end = start;
        else if (end == start + 1)
            start = end;
    }

    static float ResolveFlipbookMode(UcEmitterDefinition emitter)
    {
        if (emitter.BlendBetweenSubdivisions)
            return 3f;
        if (emitter.UseRandomSubdivision)
            return 2f;
        ResolveSubdivisionRange(emitter, out int start, out int end);
        return emitter.TextureUSubdivisions * emitter.TextureVSubdivisions > 1 &&
               end != start
            ? 1f
            : 0f;
    }

    static bool HasNonZeroRange(UcVectorRange range)
    {
        return Math.Abs(range.X.Min) > 1e-6f || Math.Abs(range.X.Max) > 1e-6f ||
               Math.Abs(range.Y.Min) > 1e-6f || Math.Abs(range.Y.Max) > 1e-6f ||
               Math.Abs(range.Z.Min) > 1e-6f || Math.Abs(range.Z.Max) > 1e-6f;
    }

    public static bool IsMeshEmitter(string className)
    {
        return string.Equals(className, "MeshEmitter", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(className, "VertMeshEmitter", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsBeamEmitter(string className)
    {
        return string.Equals(className, "BeamEmitter", StringComparison.OrdinalIgnoreCase);
    }

    static float ResolveBeamEndpointMode(string determineEndPointBy)
    {
        if (string.Equals(determineEndPointBy, "PTEP_Distance", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(determineEndPointBy, "PTEP_Distance_Absolute", StringComparison.OrdinalIgnoreCase))
            return 1f;
        if (string.Equals(determineEndPointBy, "PTEP_OffsetAsAbsolute", StringComparison.OrdinalIgnoreCase))
            return 2f;
        return 0f;
    }

    static float Midpoint(UcRange range)
    {
        return (range.Min + range.Max) * 0.5f;
    }

    static Vector4 RangeVector(float min, float max)
    {
        return new Vector4(min, max, 0f, 0f);
    }

    static void SetVectorRange(
        Material material,
        string propertyPrefix,
        UcVectorRange range)
    {
        SetVector(material, propertyPrefix + "XUc", RangeVector(range.X.Min, range.X.Max));
        SetVector(material, propertyPrefix + "YUc", RangeVector(range.Y.Min, range.Y.Max));
        SetVector(material, propertyPrefix + "ZUc", RangeVector(range.Z.Min, range.Z.Max));
    }

    static void SetColorMultiplier(
        Material material,
        UcEmitterDefinition emitter,
        string effectClassName)
    {
        UcVectorRange range = emitter.ColorMultiplierRange;
        // UE2 UMeshEmitter::RenderParticles: a mesh emitter whose UseMeshBlendMode is set draws
        // with the mesh's own material and ignores per-particle colour unless UseParticleColor
        // opts back in. White keeps the authored material brightness; the authored range would
        // dim it (e_u088_a authors 0.2 and would render the quest arrow near-black).
        if (IsMeshEmitter(emitter.ClassName) &&
            !MeshEmitterParticleColorPolicy.AppliesParticleColor(
                emitter.UseMeshBlendMode,
                emitter.UseParticleColor))
        {
            range = UcVectorRange.Uniform(1f);
            Debug.Log(
                "[L2EffectGenerator] " + (effectClassName ?? "?") + "/" + emitter.EmitterName +
                ": UseMeshBlendMode=" + UcEmitterFlagValue(
                    emitter.HasUseMeshBlendMode, emitter.UseMeshBlendMode) +
                ", UseParticleColor=" + UcEmitterFlagValue(
                    emitter.HasUseParticleColor, emitter.UseParticleColor) +
                " -> particle color off (UE2), ColorMultiplierRange " +
                FormatVectorRange(emitter.ColorMultiplierRange) + " written as 1.");
        }

        Vector4 min = new Vector4(range.X.Min, range.Y.Min, range.Z.Min, 0f);
        Vector4 max = new Vector4(range.X.Max, range.Y.Max, range.Z.Max, 0f);
        SetVector(material, "_ColorMulMin", min);
        SetVector(material, "_ColorMulMax", max);
        SetVector(material, "_ColorMultiplier", min);
    }

    /// <summary>Authored flag value, or "unset" when the UC line was absent (UE2 default applies).</summary>
    static string UcEmitterFlagValue(bool authored, bool value)
    {
        return authored ? value.ToString().ToLowerInvariant() : "unset";
    }

    static string FormatVectorRange(UcVectorRange range)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return "(" + range.X.Min.ToString("0.###", culture) + "," +
               range.Y.Min.ToString("0.###", culture) + "," +
               range.Z.Min.ToString("0.###", culture) + ")";
    }

    static void SetFloat(Material material, string property, float value)
    {
        material.SetFloat(property, value);
    }

    static void SetVector(Material material, string property, Vector4 value)
    {
        material.SetVector(property, value);
    }

    static void SetColor(Material material, string property, Color value)
    {
        material.SetColor(property, value);
    }

    static void SetTexture(Material material, string property, Texture value)
    {
        material.SetTexture(property, value);
    }
}
#endif
