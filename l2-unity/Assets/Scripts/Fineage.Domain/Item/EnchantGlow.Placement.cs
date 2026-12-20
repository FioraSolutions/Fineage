using System;
using System.Globalization;

public static partial class EnchantGlow
{
    public static bool TryParseClassic(string value, out EnchantGlowPlacement right, out EnchantGlowPlacement left)
    {
        right = EnchantGlowPlacement.None;
        left = EnchantGlowPlacement.None;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string text = value.Trim();
        int eq = text.IndexOf('=');
        if (eq >= 0 && eq < 12)
            text = text.Substring(eq + 1).Trim();

        int found = 0;
        int cursor = 0;
        while (cursor < text.Length)
        {
            int open = text.IndexOf('[', cursor);
            if (open < 0)
                break;
            int close = text.IndexOf(']', open + 1);
            if (close < 0)
                break;
            string mesh = text.Substring(open + 1, close - open - 1).Trim();
            cursor = close + 1;

            if (!TryReadVec3(text, ref cursor, out float sx, out float sy, out float sz))
                break;
            if (!TryReadVec3(text, ref cursor, out float ox, out float oy, out float oz))
            {
                ox = 0f;
                oy = 0f;
                oz = 0f;
            }

            var placement = EnchantGlowPlacement.From(mesh, sx, sy, sz, ox, oy, oz);
            if (found == 0)
                right = placement;
            else if (found == 1)
                left = placement;
            found++;
            if (found >= 2)
                break;
        }

        return found > 0;
    }

    public static EnchantGlowPlacement ParseInterlude(string mesh, string sx, string sy, string sz, string ox, string oy, string oz)
    {
        return EnchantGlowPlacement.From(
            mesh,
            ParseFloat(sx, 1f),
            ParseFloat(sy, 1f),
            ParseFloat(sz, 1f),
            ParseFloat(ox, 0f),
            ParseFloat(oy, 0f),
            ParseFloat(oz, 0f));
    }

    /// <summary>
    /// Parses Interlude weapongrp_interlude.txt rangeA/rangeB + junk2A[6]/junk2B[6].
    /// In retail Interlude weapongrp.dat, junk2A/junk2B layout depends on wpn_mesh_cnt (whether rangeB is present):
    /// - 1-mesh (rangeB empty): junk2A = [ScaleA(3), OffsetA(3)], junk2B = unused.
    /// - 2-mesh (rangeB present, duals &amp; fists): junk2A = [ScaleA(3), ScaleB(3)], junk2B = [OffsetA(3), OffsetB(3)].
    /// </summary>
    public static bool TryParseInterludeRow(string[] cols, out EnchantGlowPlacement right, out EnchantGlowPlacement left)
    {
        right = EnchantGlowPlacement.None;
        left = EnchantGlowPlacement.None;
        if (cols == null || cols.Length <= InterludeOffsetBX + 2)
            return false;

        string rangeA = Col(cols, InterludeRangeA);
        string rangeB = Col(cols, InterludeRangeB);
        bool hasLeft = EnchantGlowPlacement.IsMesh(rangeB);

        if (hasLeft)
        {
            right = ParseInterlude(
                rangeA,
                Col(cols, InterludeScaleAX),
                Col(cols, InterludeScaleAX + 1),
                Col(cols, InterludeScaleAX + 2),
                Col(cols, InterludeDualOffsetAX),
                Col(cols, InterludeDualOffsetAX + 1),
                Col(cols, InterludeDualOffsetAX + 2));
            left = ParseInterlude(
                rangeB,
                Col(cols, InterludeDualScaleBX),
                Col(cols, InterludeDualScaleBX + 1),
                Col(cols, InterludeDualScaleBX + 2),
                Col(cols, InterludeDualOffsetBX),
                Col(cols, InterludeDualOffsetBX + 1),
                Col(cols, InterludeDualOffsetBX + 2));
        }
        else
        {
            right = ParseInterlude(
                rangeA,
                Col(cols, InterludeScaleAX),
                Col(cols, InterludeScaleAX + 1),
                Col(cols, InterludeScaleAX + 2),
                Col(cols, InterludeOffsetAX),
                Col(cols, InterludeOffsetAX + 1),
                Col(cols, InterludeOffsetAX + 2));
            left = EnchantGlowPlacement.None;
        }

        return right.Present || left.Present;
    }

    static string Col(string[] cols, int index)
    {
        return index >= 0 && index < cols.Length ? cols[index] : "";
    }

    static bool TryReadVec3(string text, ref int cursor, out float x, out float y, out float z)
    {
        x = y = z = 0f;
        int open = text.IndexOf('{', cursor);
        if (open < 0)
            return false;
        int close = text.IndexOf('}', open + 1);
        if (close < 0)
            return false;
        string inner = text.Substring(open + 1, close - open - 1);
        cursor = close + 1;
        string[] parts = inner.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
            return false;
        x = ParseFloat(parts[0], 0f);
        y = ParseFloat(parts[1], 0f);
        z = ParseFloat(parts[2], 0f);
        return true;
    }

    static float ParseFloat(string text, float fallback)
    {
        if (string.IsNullOrWhiteSpace(text))
            return fallback;
        if (float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            return value;
        return fallback;
    }

    /// <summary>
    /// Interlude LineageWeapons.rangesample native diameter (~18 UU = 0.343 m at 52.5 UU/m).
    /// </summary>
    public const float RangesampleNativeLengthUu = 18f;

    /// <summary>
    /// Cross-section slimming factor on Y/Z for elongated blade weapons (swords, duals, daggers, poles)
    /// so the spherical rangesample mesh forms a sleek blade-hugging aura (~0.09-0.18 m wide) instead of a 0.5 m oval.
    /// </summary>
    public const float CrossSectionScale = 0.34f;

    /// <summary>
    /// Uniform compact scale for isotropic/spherical weapon placements (fists, maces, staves, hammers)
    /// so their aura remains spherical and hugs the fist/weapon head instead of being squashed into a blade bar.
    /// </summary>
    public const float SphericalScale = 0.72f;

    /// <summary>
    /// True when weapongrp encodes an isotropic/spherical aura (ScaleX ≈ ScaleY ≈ ScaleZ), as on fists,
    /// maces, hammers, and staves. False for elongated blade/bow placements where ScaleX &gt; ScaleY/ScaleZ.
    /// </summary>
    public static bool IsSpherical(EnchantGlowPlacement placement)
    {
        float sx = placement.ScaleX != 0f ? Math.Abs(placement.ScaleX) : 1f;
        float sy = placement.ScaleY != 0f ? Math.Abs(placement.ScaleY) : 1f;
        float sz = placement.ScaleZ != 0f ? Math.Abs(placement.ScaleZ) : 1f;
        float maxCross = Math.Max(sy, sz);
        return sx <= maxCross * 1.08f;
    }

    /// <summary>
    /// Converts weapongrp placement (scale XYZ, offset XYZ in UU) into weapon-local Unity transform.
    /// Preserves isotropic spheres for fists/maces/staves while slimming blade cross-sections on swords/duals/spears.
    /// </summary>
    public static void ComputeWeaponLocalTransform(
        EnchantGlowPlacement placement,
        float glowMeshLengthMeters,
        float glowMeshMinAlongLengthMeters,
        out float posX,
        out float posY,
        out float posZ,
        out float scaleX,
        out float scaleY,
        out float scaleZ)
    {
        float rawX = placement.ScaleX != 0f ? placement.ScaleX : 1f;
        float rawY = placement.ScaleY != 0f ? placement.ScaleY : 1f;
        float rawZ = placement.ScaleZ != 0f ? placement.ScaleZ : 1f;

        // UE2 weapongrp Offset is in rangesample's pre-scale space (multiplied by DrawScale3D = ScaleX/Y/Z):
        // e.g. Forgotten Blade (10*2.0=20 UU = +0.381m) sits on the blade instead of the grip,
        // and Saint Spear (20*1.5=30 UU = +0.571m) sits on the spearhead instead of the middle of the shaft.
        posX = placement.OffsetX * rawX * UuToMeters;
        posY = placement.OffsetY * rawY * UuToMeters;
        posZ = placement.OffsetZ * rawZ * UuToMeters;

        if (IsSpherical(placement))
        {
            scaleX = rawX * SphericalScale;
            scaleY = rawY * SphericalScale;
            scaleZ = rawZ * SphericalScale;
            return;
        }

        float maxCross = Math.Max(Math.Abs(rawY), Math.Abs(rawZ));
        float aspect = maxCross > 1e-6f ? Math.Abs(rawX) / maxCross : 2f;
        float t = (aspect - 1.08f) / (1.25f - 1.08f);
        if (t < 0f) t = 0f;
        else if (t > 1f) t = 1f;
        float crossFactor = SphericalScale + (CrossSectionScale - SphericalScale) * t;

        scaleX = rawX;
        scaleY = rawY * crossFactor;
        scaleZ = rawZ * crossFactor;
    }

    public static void ComputeWeaponLocalTransform(
        EnchantGlowPlacement placement,
        float glowMeshLengthMeters,
        out float posX,
        out float posY,
        out float posZ,
        out float scaleX,
        out float scaleY,
        out float scaleZ)
    {
        ComputeWeaponLocalTransform(
            placement,
            glowMeshLengthMeters,
            0f,
            out posX,
            out posY,
            out posZ,
            out scaleX,
            out scaleY,
            out scaleZ);
    }

    /// <summary>Retail c_u004 StartVelocity.X upper bound (16 UU/s) in meters.</summary>
    public const float BladeWispMaxStartSpeedMeters = 16f * UuToMeters;
    /// <summary>Retail c_u004 StartVelocity.X lower bound (4 UU/s) in meters.</summary>
    public const float BladeWispMinStartSpeedMeters = 4f * UuToMeters;
    /// <summary>Retail c_u004 Acceleration.X upper bound (12 UU/s^2) in meters; worst case for tip overrun.</summary>
    public const float BladeWispMaxAccelMeters = 12f * UuToMeters;
    /// <summary>Retail c_u004 Acceleration.X midpoint (10 UU/s^2) in meters, used as the emitter force.</summary>
    public const float BladeWispAccelMeters = 10f * UuToMeters;
    /// <summary>Retail c_u004 LifetimeRange (2.0 s).</summary>
    public const float BladeWispRetailLifetime = 2.0f;
    /// <summary>Shortest wisp life we keep; below this the wisp is slowed (UE2 VelocityLoss-style) instead of cut.</summary>
    public const float BladeWispMinLifetime = 0.9f;
    /// <summary>Fraction of the glow blade (from its base) that spawns wisps; the rest is travel room up to the tip.</summary>
    public const float BladeWispSpawnFraction = 0.55f;

    /// <summary>
    /// Fits c_u004 flame wisps to the glow blade (#2635). Retail Lifetime 2.0 s + StartVelocity 4..16 UU/s +
    /// Acceleration 9..12 UU/s^2 travels ~56 UU, but in UE2 the emitter lives inside the weapon's scaled frame, so the
    /// wisp dies at the blade tip. Here we derive lifetime and a speed scale from the real blade extent so the fastest
    /// wisp spawned at the far end of the spawn band reaches the tip exactly when its alpha hits 0.
    /// Inputs are positions along the blade axis (meters, same frame): glow mesh base and tip.
    /// </summary>
    public static void ComputeBladeWispMotion(
        float bladeBaseAlongMeters,
        float bladeTipAlongMeters,
        out float spawnCenterAlongMeters,
        out float spawnLengthMeters,
        out float lifetime,
        out float speedScale)
    {
        float len = bladeTipAlongMeters - bladeBaseAlongMeters;
        if (len < 1e-4f)
            len = 1e-4f;
        spawnLengthMeters = len * BladeWispSpawnFraction;
        spawnCenterAlongMeters = bladeBaseAlongMeters + spawnLengthMeters * 0.5f;
        float travel = len - spawnLengthMeters;

        float t = MaxBladeWispLifetimeForTravel(travel, BladeWispMaxStartSpeedMeters, BladeWispMaxAccelMeters);
        if (t >= BladeWispRetailLifetime)
        {
            lifetime = BladeWispRetailLifetime;
            speedScale = 1f;
            return;
        }

        if (t >= BladeWispMinLifetime)
        {
            lifetime = t;
            speedScale = 1f;
            return;
        }

        lifetime = BladeWispMinLifetime;
        float full = BladeWispMaxTravel(lifetime, 1f);
        speedScale = full > 1e-6f ? travel / full : 0f;
    }

    /// <summary>Farthest a c_u004 wisp travels along the blade in <paramref name="lifetime"/> at the given speed scale.</summary>
    public static float BladeWispMaxTravel(float lifetime, float speedScale)
    {
        return speedScale * (BladeWispMaxStartSpeedMeters * lifetime + 0.5f * BladeWispMaxAccelMeters * lifetime * lifetime);
    }

    static float MaxBladeWispLifetimeForTravel(float travel, float v, float a)
    {
        if (travel <= 0f)
            return 0f;
        // 0.5 a t^2 + v t - travel = 0
        return (float)((-v + Math.Sqrt(v * v + 2.0 * a * travel)) / a);
    }
}
