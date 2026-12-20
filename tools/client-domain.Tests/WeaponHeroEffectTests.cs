using Xunit;

namespace Fineage.Client.Domain.Tests;

public class WeaponHeroEffectTests
{
    [Fact]
    public void ResourcesPrefabPath_strips_LineageEffect_package()
    {
        Assert.Equal(
            "Data/Effects/e_u092_i/e_u092_i",
            WeaponHeroEffect.ResourcesPrefabPath("LineageEffect.e_u092_i"));
    }

    [Fact]
    public void TryParseInterludeRow_infinity_bow_row()
    {
        string[] cols = InfinityBow6619Columns();
        Assert.True(WeaponHeroEffect.TryParseInterludeRow(cols, out bool hero, out var right, out var left));
        Assert.True(hero);
        Assert.Equal("LineageEffect.e_u092_i", right.LineageEffectName);
        Assert.Equal(0f, right.Attach.OffsetX);
        Assert.Equal(1f, right.Attach.OffsetY);
        Assert.Equal(0f, right.Attach.OffsetZ);
        Assert.Equal(1f, right.Attach.ScaleX);
        Assert.Equal(1f, right.Attach.ScaleY);
        Assert.True(left.Present);
        Assert.Equal(right.LineageEffectName, left.LineageEffectName);
    }

    [Fact]
    public void TryParseInterludeRow_dual_hero_fist_has_distinct_hands()
    {
        string[] cols = DualFist6618Columns();
        Assert.True(WeaponHeroEffect.TryParseInterludeRow(cols, out _, out var right, out var left));
        Assert.Equal("LineageEffect.e_u092_h", right.LineageEffectName);
        Assert.Equal("LineageEffect.e_u092_h", left.LineageEffectName);
        Assert.Equal(0f, right.Attach.OffsetY);
        Assert.Equal(1f, left.Attach.OffsetY, 3);
    }

    [Fact]
    public void UuToMeters_matches_enchant_weapon_attach_contract()
    {
        Assert.Equal(EnchantGlow.UuToMeters, WeaponHeroEffect.UuToMeters);
        Assert.Equal(L2WorldUnits.UuToUnity, WeaponHeroEffect.UuToMeters);
    }

    [Fact]
    public void TryParseInterludeRow_non_hero_returns_false()
    {
        string[] cols = new string[90];
        cols[WeaponHeroEffect.InterludeIsHero] = "0";
        cols[WeaponHeroEffect.InterludeEffA] = "LineageEffect.e_u092_a";
        Assert.False(WeaponHeroEffect.TryParseInterludeRow(cols, out bool hero, out _, out _));
        Assert.False(hero);
    }

    static string[] InfinityBow6619Columns()
    {
        var cols = new string[90];
        cols[WeaponHeroEffect.InterludeIsHero] = "1";
        cols[WeaponHeroEffect.InterludeEffA] = "LineageEffect.e_u092_i";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 0] = "0";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 1] = "1";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 2] = "0";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 3] = "1";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 4] = "1";
        return cols;
    }

    static string[] DualFist6618Columns()
    {
        var cols = new string[90];
        cols[WeaponHeroEffect.InterludeIsHero] = "1";
        cols[WeaponHeroEffect.InterludeEffA] = "LineageEffect.e_u092_h";
        cols[WeaponHeroEffect.InterludeEffB] = "LineageEffect.e_u092_h";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 1] = "0";
        cols[WeaponHeroEffect.InterludeJunk1B0 + 1] = "1";
        cols[WeaponHeroEffect.InterludeJunk1A0 + 3] = "0";
        cols[WeaponHeroEffect.InterludeJunk1B0 + 0] = "1";
        cols[WeaponHeroEffect.InterludeJunk1B0 + 1] = "1";
        cols[WeaponHeroEffect.InterludeJunk1B0 + 2] = "1";
        cols[WeaponHeroEffect.InterludeJunk1B0 + 3] = "1";
        return cols;
    }
}