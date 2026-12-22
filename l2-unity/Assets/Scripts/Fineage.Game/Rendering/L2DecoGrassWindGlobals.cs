using System;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Single source for TerrainInfo deco grass wind (<see cref="L2Ue2MaterialApply.GrassShaderName"/>).
/// StaticMesh <see cref="L2StaticMeshSwaySystem"/> uses <see cref="L2StaticMeshSwayStep"/> instead.
/// Values come from <c>env-wind.ini</c> [WIND] Speed/Direction and retail grass material movement.
/// </summary>
public static class L2DecoGrassWindGlobals
{
    public const string GrassWindStrengthProperty = "_Wind_Stength";
    public const string GrassMovementProperty = "_WindMovement";

    /// <summary>Interlude <c>Env.int</c> [WIND] Speed at rest (see streaming <c>env-wind.ini</c>).</summary>
    public const float RetailEnvWindSpeed = 48f;

    /// <summary>Committed Dark Elf deco grass (<c>Darkelf_grass002.mat</c>) retail bake.</summary>
    public const float ReferenceMaterialMovement = 1.5f;

    /// <summary>Committed retail gust scale on the same material.</summary>
    public const float ReferenceMaterialStrength = 0.06f;

    /// <summary>
    /// <see cref="L2WorldWind"/> <c>speed</c> before #2007 raised it to <c>1f</c> (#2392 regression on L2Grass).
    /// </summary>
    public const float MovementWindowScale = 0.22f;

    static readonly int GrassStrengthId = Shader.PropertyToID(GrassWindStrengthProperty);
    static readonly int GrassMovementId = Shader.PropertyToID(GrassMovementProperty);

    static bool _parsed;
    static float _envSpeed = RetailEnvWindSpeed;
    static Vector2 _direction = new Vector2(0f, 1f);

    public static float EffectiveMovementScale => MovementWindowScale * (_envSpeed / RetailEnvWindSpeed);

    public static Vector2 Direction
    {
        get
        {
            EnsureParsed();
            return _direction;
        }
    }

    public static float EnvWindSpeed
    {
        get
        {
            EnsureParsed();
            return _envSpeed;
        }
    }

    /// <summary>Wind globals for <see cref="L2WorldWind"/> and deco instancing.</summary>
    public static void PushShaderGlobals()
    {
        EnsureParsed();
        float scale = EffectiveMovementScale;
        Vector2 dir = _direction.sqrMagnitude < 1e-6f ? Vector2.right : _direction.normalized;
        Vector4 movement = new Vector4(
            dir.x * ReferenceMaterialMovement * scale,
            dir.y * ReferenceMaterialMovement * scale,
            0f,
            0f);
        float strength = ReferenceMaterialStrength * (_envSpeed / RetailEnvWindSpeed);
        Shader.SetGlobalFloat(GrassStrengthId, strength);
        Shader.SetGlobalVector(GrassMovementId, movement);
    }

    /// <summary>Per-instance wind on deco draws; scales the material's retail movement by the shared window.</summary>
    public static void ApplyTo(Material material, MaterialPropertyBlock block)
    {
        if (material == null || block == null || !L2Ue2MaterialApply.IsGrassShader(material.shader))
            return;

        EnsureParsed();
        float scale = EffectiveMovementScale;
        float speedRatio = _envSpeed / RetailEnvWindSpeed;

        if (material.HasProperty(GrassMovementId))
        {
            Vector4 baked = material.GetVector(GrassMovementId);
            float mag = new Vector2(baked.x, baked.y).magnitude;
            if (mag < 1e-6f)
            {
                Vector2 dir = _direction.sqrMagnitude < 1e-6f ? Vector2.right : _direction.normalized;
                baked = new Vector4(
                    dir.x * ReferenceMaterialMovement * scale,
                    dir.y * ReferenceMaterialMovement * scale,
                    0f,
                    0f);
            }
            else
            {
                baked.x *= scale;
                baked.y *= scale;
            }

            block.SetVector(GrassMovementId, baked);
        }

        if (material.HasProperty(GrassStrengthId))
        {
            float baked = material.GetFloat(GrassStrengthId);
            if (baked <= 0f)
                baked = ReferenceMaterialStrength;
            block.SetFloat(GrassStrengthId, baked * speedRatio);
        }
    }

    static void EnsureParsed()
    {
        if (_parsed)
            return;
        _parsed = true;
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[DecoGrassWind] env wind missing at " + path + "; using retail Speed=" + RetailEnvWindSpeed);
            return;
        }

        string text = File.ReadAllText(path);
        ParseWindIni(text, path);
    }

    static void ParseWindIni(string text, string source)
    {
        if (L2StaticMeshSwayData.TryParseWindDirection(text, source, out Vector3 dir))
            _direction = new Vector2(dir.x, dir.y);

        bool inWind = false;
        foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#')
                continue;
            if (line[0] == '[')
            {
                inWind = string.Equals(line, "[WIND]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inWind || !line.StartsWith("Speed=", StringComparison.OrdinalIgnoreCase))
                continue;
            if (float.TryParse(line.Substring("Speed=".Length), NumberStyles.Float, CultureInfo.InvariantCulture, out float speed)
                && speed > 0f && !float.IsInfinity(speed))
            {
                _envSpeed = speed;
            }
            else
            {
                Debug.LogError("[DecoGrassWind] unparseable Speed in " + source);
            }
        }
    }

    /// <summary>Scales retail material movement by the shared window (unit-tested against Dark Elf reference).</summary>
    public static Vector4 ScaledMovement(Vector4 materialMovement)
    {
        float scale = EffectiveMovementScale;
        return new Vector4(materialMovement.x * scale, materialMovement.y * scale, materialMovement.z, materialMovement.w);
    }
}