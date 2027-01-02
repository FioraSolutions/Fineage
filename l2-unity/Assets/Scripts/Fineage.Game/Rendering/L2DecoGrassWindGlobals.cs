using UnityEngine;

/// <summary>
/// Shader push for TerrainInfo deco grass (<see cref="L2Ue2MaterialApply.GrassShaderName"/>).
/// Timing comes from <see cref="L2DecoGrassWindSystem"/> + <c>env-wind.ini</c>; materials keep retail
/// <c>_WindMovement</c> / <c>_Wind_Stength</c> bakes.
/// </summary>
public static class L2DecoGrassWindGlobals
{
    public const string GrassWindStrengthProperty = "_Wind_Stength";
    public const string GrassMovementProperty = "_WindMovement";

    /// <summary>Retail bake on committed <c>Darkelf_grass002.mat</c> (movement magnitude).</summary>
    public const float ReferenceMaterialMovementMagnitude = 1.5f;

    /// <summary>Retail bake on committed <c>Darkelf_grass002.mat</c>.</summary>
    public const float ReferenceMaterialStrength = 0.06f;

    static readonly int GrassStrengthId = Shader.PropertyToID(GrassWindStrengthProperty);
    static readonly int GrassMovementId = Shader.PropertyToID(GrassMovementProperty);

    public static void PushShaderGlobals()
    {
        if (!L2DecoGrassWindEnv.TryGetLoaded(out L2DecoGrassWindEnv.Snapshot env))
            return;
        PushShaderGlobals(
            new L2DecoGrassWindStep.GlobalState { CurrentSpeed = L2DecoGrassWindSystem.CurrentSpeed },
            env);
    }

    public static void PushShaderGlobals(L2DecoGrassWindStep.GlobalState global, L2DecoGrassWindEnv.Snapshot env)
    {
        if (env == null || !env.Valid)
            return;

        float scale = L2DecoGrassWindStep.MovementScale(global.CurrentSpeed, env.Speed);
        Vector2 dir = env.Direction.sqrMagnitude < 1e-6f ? Vector2.right : env.Direction.normalized;
        float mag = ReferenceMaterialMovementMagnitude * scale;
        Vector4 movement = new Vector4(dir.x * mag, dir.y * mag, 0f, 0f);
        Shader.SetGlobalFloat(GrassStrengthId, ReferenceMaterialStrength * scale);
        Shader.SetGlobalVector(GrassMovementId, movement);
    }

    /// <summary>Per-instance wind on deco draws; scales the material's retail movement by gust speed.</summary>
    public static void ApplyTo(Material material, MaterialPropertyBlock block)
    {
        if (material == null || block == null || !L2Ue2MaterialApply.IsGrassShader(material.shader))
            return;

        if (!L2DecoGrassWindEnv.TryGetLoaded(out L2DecoGrassWindEnv.Snapshot env))
            return;

        var global = new L2DecoGrassWindStep.GlobalState { CurrentSpeed = L2DecoGrassWindSystem.CurrentSpeed };
        ApplyTo(material, block, global, env);
    }

    public static void ApplyTo(
        Material material,
        MaterialPropertyBlock block,
        L2DecoGrassWindStep.GlobalState global,
        L2DecoGrassWindEnv.Snapshot env)
    {
        if (material == null || block == null || env == null || !env.Valid)
            return;

        float scale = L2DecoGrassWindStep.MovementScale(global.CurrentSpeed, env.Speed);
        Vector2 dir = env.Direction.sqrMagnitude < 1e-6f ? Vector2.right : env.Direction.normalized;

        if (material.HasProperty(GrassMovementId))
        {
            Vector4 baked = material.GetVector(GrassMovementId);
            float mag = new Vector2(baked.x, baked.y).magnitude;
            if (mag < 1e-6f)
            {
                Debug.LogError("[DecoGrassWind] grass material missing retail _WindMovement on " + material.name);
                return;
            }

            baked.x = dir.x * mag * scale;
            baked.y = dir.y * mag * scale;
            block.SetVector(GrassMovementId, baked);
        }
        else
        {
            Debug.LogError("[DecoGrassWind] grass material has no _WindMovement: " + material.name);
        }

        if (material.HasProperty(GrassStrengthId))
        {
            float baked = material.GetFloat(GrassStrengthId);
            if (baked <= 0f)
            {
                Debug.LogError("[DecoGrassWind] grass material missing retail _Wind_Stength on " + material.name);
                return;
            }

            block.SetFloat(GrassStrengthId, baked * scale);
        }
        else
        {
            Debug.LogError("[DecoGrassWind] grass material has no _Wind_Stength: " + material.name);
        }
    }

    /// <summary>Scales retail material movement by the env gust ratio (unit-tested against Dark Elf reference).</summary>
    public static Vector4 ScaledMovement(Vector4 materialMovement, float movementScale)
    {
        return new Vector4(
            materialMovement.x * movementScale,
            materialMovement.y * movementScale,
            materialMovement.z,
            materialMovement.w);
    }
}