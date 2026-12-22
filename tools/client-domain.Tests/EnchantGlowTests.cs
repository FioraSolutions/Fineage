using System.Collections.Generic;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public class EnchantGlowTests
{
    public EnchantGlowTests()
    {
        EnchantGlow.Reset();
        EnchantGlow.LoadText(EnchantGlow.DefaultLevels);
    }

    [Fact]
    public void Cap_clamps_to_the_official_0_127_range()
    {
        Assert.Equal(0, EnchantGlow.Cap(-3));
        Assert.Equal(15, EnchantGlow.Cap(15));
        Assert.Equal(127, EnchantGlow.Cap(200));
    }

    [Fact]
    public void TryStyle_hides_glow_below_plus_four()
    {
        Assert.False(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 0, out _));
        Assert.False(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 3, out _));
        Assert.False(EnchantGlow.TryStyle(EnchantGlow.KindArmor, 3, out _));
    }

    [Fact]
    public void TryStyle_follows_retail_Interlude_Env_int_color_steps()
    {
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 4, out EnchantGlowStyle paleBlue));
        Assert.Equal(4, paleBlue.Level);
        Assert.True(paleBlue.B > paleBlue.R);
        Assert.Equal(0.10f, paleBlue.Opacity, 3);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 7, out EnchantGlowStyle blue7));
        Assert.Equal(7, blue7.Level);
        Assert.True(blue7.B > blue7.R);
        Assert.Equal(0.40f, blue7.Opacity, 3);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 15, out EnchantGlowStyle blue15));
        Assert.Equal(15, blue15.Level);
        Assert.True(blue15.B > 0.99f && blue15.R < 0.01f);
        Assert.Equal(1.00f, blue15.Opacity, 3);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 16, out EnchantGlowStyle red16));
        Assert.Equal(16, red16.Level);
        Assert.True(red16.R > red16.B);

        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 20, out EnchantGlowStyle high));
        Assert.Equal(20, high.Level);
        Assert.True(high.R > 0.85f && high.B < 0.01f);
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 127, out EnchantGlowStyle cap));
        Assert.Equal(20, cap.Level);
    }

    [Fact]
    public void Armor_uses_the_same_hue_at_a_lower_intensity()
    {
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 7, out EnchantGlowStyle weapon));
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindArmor, 7, out EnchantGlowStyle armor));
        Assert.Equal(weapon.R, armor.R);
        Assert.Equal(weapon.G, armor.G);
        Assert.Equal(weapon.B, armor.B);
        Assert.True(armor.Intensity < weapon.Intensity);
    }

    [Fact]
    public void ParseClassic_reads_the_squire_sword_rangesample()
    {
        const string raw =
            "Enchanted={{[LineageWeapons.rangesample];{0.95;0.55;0.55};{11.0;0.0;0.0};{0.0;0.0;0.0};0.0;0.0;0.0;{0.0;0.0;0.0};{0.0;0.0;0.0};{0.0;0.0;0.0}}}";
        Assert.True(EnchantGlow.TryParseClassic(raw, out EnchantGlowPlacement right, out EnchantGlowPlacement left));
        Assert.True(right.Present);
        Assert.Equal(EnchantGlow.DefaultMesh, right.Mesh);
        Assert.Equal(0.95f, right.ScaleX, 5);
        Assert.Equal(0.55f, right.ScaleY, 5);
        Assert.Equal(11f, right.OffsetX, 5);
        Assert.Equal(0f, right.OffsetY, 5);
        Assert.False(left.Present);
    }

    [Fact]
    public void ParseClassic_ignores_an_explicit_None_mesh()
    {
        const string raw =
            "Enchanted={{[None];{1.0;1.0;1.0};{0.0;0.0;0.0};{0.0;0.0;0.0};0.0;0.0;0.0;{0.0;0.0;0.0};{0.0;0.0;0.0};{0.0;0.0;0.0}}}";
        Assert.True(EnchantGlow.TryParseClassic(raw, out EnchantGlowPlacement right, out EnchantGlowPlacement left));
        Assert.False(right.Present);
        Assert.False(left.Present);
    }

    [Fact]
    public void ParseClassic_reads_a_second_hand()
    {
        const string raw =
            "{{[LineageWeapons.rangesample];{0.65;0.65;0.65};{0.0;4.0;0.0};{0.0;3.0;0.0};0.6;0.1;0.0;{0.0;0.0;0.0};{0.0;0.0;0.0};{0.0;0.0;0.0}};{[LineageWeapons.rangesample];{0.6;0.6;0.6};{0.0;-4.0;0.0};{0.0;0.0;0.0};0.0;0.0;0.0;{0.0;0.0;0.0};{0.0;0.0;0.0};{0.0;0.0;0.0}}}";
        Assert.True(EnchantGlow.TryParseClassic(raw, out EnchantGlowPlacement right, out EnchantGlowPlacement left));
        Assert.True(right.Present);
        Assert.True(left.Present);
        Assert.Equal(4f, right.OffsetY, 5);
        Assert.Equal(-4f, left.OffsetY, 5);
        EnchantGlowPlacement picked = EnchantGlow.PickHand(right, left, true);
        Assert.Equal(-4f, picked.OffsetY, 5);
    }

    [Fact]
    public void ParseInterludeRow_uses_the_documented_rangeA_columns()
    {
        Assert.Equal(70, EnchantGlow.InterludeRangeA);
        Assert.Equal(71, EnchantGlow.InterludeRangeB);
        Assert.Equal(72, EnchantGlow.InterludeScaleAX);
        Assert.Equal(75, EnchantGlow.InterludeOffsetAX);

        var cols = new string[85];
        for (int i = 0; i < cols.Length; i++)
            cols[i] = "";
        cols[70] = "LineageWeapons.rangesample";
        cols[72] = "0.94999999";
        cols[73] = "0.55000001";
        cols[74] = "0.55000001";
        cols[75] = "11.00000000";
        cols[76] = "0.00000000";
        cols[77] = "0.00000000";

        Assert.True(EnchantGlow.TryParseInterludeRow(cols, out EnchantGlowPlacement right, out EnchantGlowPlacement left));
        Assert.True(right.Present);
        Assert.False(left.Present);
        Assert.Equal(EnchantGlow.DefaultMesh, right.Mesh);
        Assert.Equal(0.94999999f, right.ScaleX, 5);
        Assert.Equal(11f, right.OffsetX, 5);
        Assert.Equal(L2WorldUnits.UuToUnity, EnchantGlow.UuToMeters, 6);
    }

    [Fact]
    public void DefaultLevels_parse_as_weapon_and_armor_tables()
    {
        Dictionary<string, List<EnchantGlowStyle>> tables = EnchantGlow.ParseLevels(EnchantGlow.DefaultLevels);
        Assert.True(tables.ContainsKey(EnchantGlow.KindWeapon));
        Assert.True(tables.ContainsKey(EnchantGlow.KindArmor));
        Assert.Equal(4, tables[EnchantGlow.KindWeapon][0].Level);
        Assert.Equal(20, tables[EnchantGlow.KindWeapon][^1].Level);
    }

    [Fact]
    public void ComputeWeaponLocalTransform_converts_weapongrp_offsets_using_52_5_uu_per_meter()
    {
        EnchantGlowPlacement placement = EnchantGlowPlacement.From(
            EnchantGlow.DefaultMesh,
            2.0f,
            1.5f,
            1.5f,
            10.0f,
            -1f,
            0f);
        EnchantGlow.ComputeWeaponLocalTransform(placement, 0.343f, -0.1715f, out float px, out float py, out float pz, out float sx, out float sy, out float sz);
        Assert.Equal(10f * 2.0f / L2WorldUnits.UuPerMeter, px, 5);
        Assert.Equal(-1f * 1.5f / L2WorldUnits.UuPerMeter, py, 5);
        Assert.Equal(0f, pz, 5);
        Assert.Equal(2.0f, sx, 5);
        Assert.Equal(1.5f * EnchantGlow.CrossSectionScale, sy, 5);
        Assert.Equal(1.5f * EnchantGlow.CrossSectionScale, sz, 5);
    }

    [Fact]
    public void TryParseInterludeRow_dual_sword_unpacks_ScaleA_ScaleB_OffsetA_OffsetB()
    {
        // Retail Tallum Blade * Dark Legion's Edge (ID=6580):
        // junk2A = [1.4, 0.8, 0.8, 1.5, 0.8, 0.8], junk2B = [12.0, 0, 0, 11.5, 0, 0]
        var cols = new string[85];
        for (int i = 0; i < cols.Length; i++)
            cols[i] = "";
        cols[70] = "LineageWeapons.rangesample";
        cols[71] = "LineageWeapons.rangesample";
        cols[72] = "1.40000000"; cols[73] = "0.80000001"; cols[74] = "0.80000001";
        cols[75] = "1.50000000"; cols[76] = "0.80000001"; cols[77] = "0.80000001";
        cols[78] = "12.00000000"; cols[79] = "0.00000000"; cols[80] = "0.00000000";
        cols[81] = "11.50000000"; cols[82] = "0.00000000"; cols[83] = "0.00000000";

        Assert.True(EnchantGlow.TryParseInterludeRow(cols, out EnchantGlowPlacement right, out EnchantGlowPlacement left));
        Assert.True(right.Present);
        Assert.True(left.Present);

        // Right hand (Tallum Blade)
        Assert.Equal(1.4f, right.ScaleX, 4);
        Assert.Equal(0.8f, right.ScaleY, 4);
        Assert.Equal(12.0f, right.OffsetX, 4);

        // Left hand (Dark Legion's Edge) - must NOT get ScaleX=12.0!
        Assert.Equal(1.5f, left.ScaleX, 4);
        Assert.Equal(0.8f, left.ScaleY, 4);
        Assert.Equal(11.5f, left.OffsetX, 4);

        EnchantGlow.ComputeWeaponLocalTransform(left, 0.343f, out float lpx, out _, out _, out float lsx, out float lsy, out float lsz);
        Assert.Equal(11.5f * 1.5f / L2WorldUnits.UuPerMeter, lpx, 4);
        Assert.Equal(1.5f, lsx, 4);
        Assert.Equal(0.8f * EnchantGlow.CrossSectionScale, lsy, 4);
        Assert.Equal(0.8f * EnchantGlow.CrossSectionScale, lsz, 4);
    }

    [Fact]
    public void TryParseInterludeRow_dual_fist_stays_isotropic_sphere_on_both_hands()
    {
        // Retail Demon Splinter (ID=6371):
        // junk2A = [0.9, 0.9, 0.9, 0.9, 0.9, 0.9], junk2B = [0, 1, 2, 0, 1, 2]
        var cols = new string[85];
        for (int i = 0; i < cols.Length; i++)
            cols[i] = "";
        cols[70] = "LineageWeapons.rangesample";
        cols[71] = "LineageWeapons.rangesample";
        cols[72] = "0.9"; cols[73] = "0.9"; cols[74] = "0.9";
        cols[75] = "0.9"; cols[76] = "0.9"; cols[77] = "0.9";
        cols[78] = "0.0"; cols[79] = "1.0"; cols[80] = "2.0";
        cols[81] = "0.0"; cols[82] = "1.0"; cols[83] = "2.0";

        Assert.True(EnchantGlow.TryParseInterludeRow(cols, out EnchantGlowPlacement right, out EnchantGlowPlacement left));
        Assert.True(EnchantGlow.IsSpherical(right));
        Assert.True(EnchantGlow.IsSpherical(left));

        foreach (EnchantGlowPlacement hand in new[] { right, left })
        {
            Assert.Equal(0.9f, hand.ScaleX, 4);
            Assert.Equal(0.9f, hand.ScaleY, 4);
            Assert.Equal(0.9f, hand.ScaleZ, 4);
            Assert.Equal(0f, hand.OffsetX, 4);
            Assert.Equal(1f, hand.OffsetY, 4);
            Assert.Equal(2f, hand.OffsetZ, 4);

            EnchantGlow.ComputeWeaponLocalTransform(hand, 0.343f, out float px, out float py, out float pz, out float sx, out float sy, out float sz);
            Assert.Equal(0f, px, 4);
            Assert.Equal(1f * 0.9f / L2WorldUnits.UuPerMeter, py, 4);
            Assert.Equal(2f * 0.9f / L2WorldUnits.UuPerMeter, pz, 4);
            // Must remain spherical (sx == sy == sz), never squashed into a dual-sword bar!
            Assert.Equal(0.9f * EnchantGlow.SphericalScale, sx, 4);
            Assert.Equal(sx, sy, 4);
            Assert.Equal(sx, sz, 4);
        }
    }

    [Fact]
    public void Retail_dagger_weapongrp_is_elongated_not_spherical_wisp_placement()
    {
        // dagger_m00_wp (weapongrp id 10): junk2A = [0.75, 0.5, 0.5, 11.0, -0.5, 0.0] — c_u004 along blade, not c_u007 fist/mace sphere.
        var dagger = EnchantGlowPlacement.From(EnchantGlow.DefaultMesh, 0.75f, 0.5f, 0.5f, 11f, 0f, 0f);
        Assert.False(EnchantGlow.IsSpherical(dagger));
    }

    [Fact]
    public void ComputeWeaponLocalTransform_preserves_sphere_for_mace_and_slims_spear_bow_and_2h()
    {
        // Arcana Mace (6579): (1.1, 1.1, 1.1) @ (17.5, 0, 0) -> spherical
        var mace = EnchantGlowPlacement.From(EnchantGlow.DefaultMesh, 1.1f, 1.1f, 1.1f, 17.5f, 0f, 0f);
        Assert.True(EnchantGlow.IsSpherical(mace));
        EnchantGlow.ComputeWeaponLocalTransform(mace, 0.343f, out float mpx, out _, out _, out float msx, out float msy, out float msz);
        Assert.Equal(17.5f * 1.1f / L2WorldUnits.UuPerMeter, mpx, 4);
        Assert.Equal(msx, msy, 4);
        Assert.Equal(msx, msz, 4);

        // Saint Spear (6370): (1.5, 1.0, 1.0) @ (20, 0, 0) -> elongated blade
        var spear = EnchantGlowPlacement.From(EnchantGlow.DefaultMesh, 1.5f, 1.0f, 1.0f, 20f, 0f, 0f);
        Assert.False(EnchantGlow.IsSpherical(spear));
        EnchantGlow.ComputeWeaponLocalTransform(spear, 0.343f, out float spx, out _, out _, out float ssx, out float ssy, out _);
        Assert.Equal(20f * 1.5f / L2WorldUnits.UuPerMeter, spx, 4);
        Assert.Equal(1.5f, ssx, 4);
        Assert.Equal(1.0f * EnchantGlow.CrossSectionScale, ssy, 4);

        // Draconic Bow (7575): (1.6, 1.3, 1.3) @ (0, 0, 0) -> centered, mildly slimmed
        var bow = EnchantGlowPlacement.From(EnchantGlow.DefaultMesh, 1.6f, 1.3f, 1.3f, 0f, 0f, 0f);
        Assert.False(EnchantGlow.IsSpherical(bow));
        EnchantGlow.ComputeWeaponLocalTransform(bow, 0.343f, out float bpx, out _, out _, out float bsx, out float bsy, out float bsz);
        Assert.Equal(0f, bpx, 4);
        Assert.Equal(1.6f, bsx, 4);
        Assert.True(bsy < 1.3f && bsy > 0.3f);
        Assert.Equal(bsy, bsz, 4);
    }

    [Fact]
    public void Retail_progression_is_visible_at_plus4_and_scales_particles_from_plus7()
    {
        EnchantGlow.Reset();
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 4, out EnchantGlowStyle s4));
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 6, out EnchantGlowStyle s6));
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 7, out EnchantGlowStyle s7));
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 15, out EnchantGlowStyle s15));
        Assert.True(EnchantGlow.TryStyle(EnchantGlow.KindWeapon, 16, out EnchantGlowStyle s16));

        Assert.True(s4.Intensity >= 2.0f, "+4 must compensate Linear URP so mesh aura is clearly visible");
        Assert.True(s6.B > s4.B);
        Assert.True(s7.B > s6.B);
        Assert.True(s7.Opacity > s6.Opacity);
        Assert.True(s7.Num > s6.Num);
        Assert.True(s15.B > s7.B);
        Assert.True(s15.Opacity > s7.Opacity);
        Assert.True(s16.R > s16.B);
    }

    [Fact]
    public void ComputeParticleParams_matches_calibrated_c_u004_budget()
    {
        EnchantGlow.ComputeParticleParams(6, out float r6, out int m6, out float a6, out float h6);
        Assert.Equal(0f, r6);
        Assert.Equal(0, m6);

        EnchantGlow.ComputeParticleParams(7, out float r7, out int m7, out float a7, out float h7);
        Assert.Equal(3.5f, r7, 3);
        Assert.Equal(8, m7);
        Assert.Equal(0.45f, a7, 3);
        Assert.Equal(1.80f, h7, 3);

        EnchantGlow.ComputeParticleParams(10, out float r10, out int m10, out float a10, out float h10);
        Assert.Equal(5.0f, r10, 3);
        Assert.Equal(10, m10);
        Assert.Equal(0.60f, a10, 3);
        Assert.Equal(2.40f, h10, 3);

        EnchantGlow.ComputeParticleParams(15, out float r15, out int m15, out float a15, out float h15);
        Assert.Equal(7.0f, r15, 3);
        Assert.Equal(14, m15);
        Assert.Equal(0.75f, a15, 3);
        Assert.Equal(3.00f, h15, 3);

        EnchantGlow.ComputeParticleParams(16, out float r16, out int m16, out float a16, out float h16);
        Assert.Equal(7.5f, r16, 3);
        Assert.Equal(14, m16);
        Assert.Equal(0.80f, a16, 3);
        Assert.Equal(3.20f, h16, 3);

        EnchantGlow.ComputeParticleParams(20, out float r20, out int m20, out float a20, out float h20);
        Assert.Equal(9.0f, r20, 3);
        Assert.Equal(18, m20);
        Assert.Equal(0.90f, a20, 3);
        Assert.Equal(3.80f, h20, 3);
    }

    [Fact]
    public void ForgottenBlade_starts_past_grip_and_SaintSpear_covers_spearhead()
    {
        float halfNative = EnchantGlow.RangesampleNativeLengthUu * EnchantGlow.UuToMeters * 0.5f;

        // Forgotten Blade (6364): ScaleX=2.0, OffsetX=10.0 UU -> center +0.381m, halfLen 0.343m -> start +0.038m (> 0 grip!)
        var fb = EnchantGlowPlacement.From(EnchantGlow.DefaultMesh, 2.0f, 1.5f, 1.5f, 10.0f, 0f, 0f);
        EnchantGlow.ComputeWeaponLocalTransform(fb, 0.343f, out float fbPx, out _, out _, out float fbSx, out _, out _);
        float fbStart = fbPx - fbSx * halfNative;
        float fbEnd = fbPx + fbSx * halfNative;
        Assert.True(fbStart > 0f, $"Forgotten Blade glow must start past the grip/hand (got {fbStart:F3} m)");
        Assert.True(fbEnd > 0.60f, $"Forgotten Blade glow must reach the blade tip (got {fbEnd:F3} m)");

        // Saint Spear (6370): ScaleX=1.5, OffsetX=20.0 UU -> center +0.571m, halfLen 0.257m -> [+0.314 .. +0.828m] (spearhead!)
        var ss = EnchantGlowPlacement.From(EnchantGlow.DefaultMesh, 1.5f, 1.0f, 1.0f, 20.0f, 0f, 0f);
        EnchantGlow.ComputeWeaponLocalTransform(ss, 0.343f, out float ssPx, out _, out _, out float ssSx, out _, out _);
        float ssStart = ssPx - ssSx * halfNative;
        float ssEnd = ssPx + ssSx * halfNative;
        Assert.True(ssStart > 0.30f, $"Saint Spear glow must sit on the upper shaft/spearhead (got start {ssStart:F3} m)");
        Assert.True(ssEnd > 0.80f, $"Saint Spear glow must cover the spearhead blade (got end {ssEnd:F3} m)");
    }

    [Theory]
    [InlineData(0.15f)]
    [InlineData(0.34f)]
    [InlineData(0.69f)]
    [InlineData(1.2f)]
    public void ComputeBladeWispMotion_fastest_wisp_fades_at_blade_tip(float bladeLen)
    {
        const float baseAlong = 0.05f;
        EnchantGlow.ComputeBladeWispMotion(baseAlong, baseAlong + bladeLen,
            out float center, out float spawnLen, out float lifetime, out float speedScale);

        Assert.True(center - spawnLen * 0.5f >= baseAlong - 1e-5f);
        float farthest = center + spawnLen * 0.5f + EnchantGlow.BladeWispMaxTravel(lifetime, speedScale);
        Assert.True(farthest <= baseAlong + bladeLen + 1e-4f, "overrun: " + farthest);
        Assert.InRange(lifetime, EnchantGlow.BladeWispMinLifetime - 1e-4f, EnchantGlow.BladeWispRetailLifetime + 1e-4f);
        Assert.InRange(speedScale, 0f, 1f);
    }

    [Fact]
    public void ComputeBladeWispMotion_keeps_retail_lifetime_when_blade_is_long_enough()
    {
        EnchantGlow.ComputeBladeWispMotion(0f, 5f, out _, out _, out float lifetime, out float speedScale);
        Assert.Equal(EnchantGlow.BladeWispRetailLifetime, lifetime);
        Assert.Equal(1f, speedScale);
    }
}
