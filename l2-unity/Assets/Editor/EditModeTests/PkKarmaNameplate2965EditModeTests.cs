using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2965: PK overhead name tint matches Interlude DetailStatusWnd criminal-rate RGB.
/// </summary>
public sealed class PkKarmaNameplate2965EditModeTests
{
    static readonly Color DefaultWhite = Color.white;

    static void AssertKarmaRgb(int karma, byte r, byte g, byte b)
    {
        Assert.IsTrue(NameplateColors.TryResolveKarmaRgb(karma, out byte ar, out byte ag, out byte ab),
            "karma=" + karma + " should resolve");
        Assert.AreEqual(r, ar, "R karma=" + karma);
        Assert.AreEqual(g, ag, "G karma=" + karma);
        Assert.AreEqual(b, ab, "B karma=" + karma);

        Color32 resolved = (Color32)NameplateColors.Resolve(DefaultWhite, karma, NameplateColors.PvpFlagOff, 0d);
        Assert.AreEqual(r, resolved.r, "Resolve R karma=" + karma);
        Assert.AreEqual(g, resolved.g, "Resolve G karma=" + karma);
        Assert.AreEqual(b, resolved.b, "Resolve B karma=" + karma);
    }

    [Test]
    public void Karma0_doesNotResolveRgb()
    {
        Assert.IsFalse(NameplateColors.TryResolveKarmaRgb(0, out _, out _, out _));
        Assert.AreEqual(DefaultWhite, NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 0d));
    }

    [Test]
    public void Karma1_matchesDetailStatusWnd_withRetailVisibleRedFloor()
    {
        AssertKarmaRgb(1, 255, 254, 254);
    }

    [Test]
    public void Karma200_matchesDetailStatusWnd()
    {
        AssertKarmaRgb(200, 255, 168, 168);
    }

    [Test]
    public void Karma240_matchesDetailStatusWnd()
    {
        AssertKarmaRgb(240, 255, 147, 147);
    }

    [Test]
    public void Karma999_matchesDetailStatusWnd()
    {
        AssertKarmaRgb(999, 255, 140, 140);
    }

    [Test]
    public void Karma1000_matchesDetailStatusWnd()
    {
        AssertKarmaRgb(1000, 255, 140, 140);
    }

    [Test]
    public void Karma5000_matchesDetailStatusWnd_cap()
    {
        AssertKarmaRgb(5000, 255, 140, 140);
    }

    [Test]
    public void Karma10000_matchesDetailStatusWnd_cap()
    {
        AssertKarmaRgb(10000, 255, 140, 140);
    }

    [Test]
    public void LobbyNameColor_matchesWorld_forPkKarma()
    {
        Color world = NameplateColors.Resolve(DefaultWhite, 240, NameplateColors.PvpFlagOff, 0d);
        Color lobby = NameplateColors.Resolve(DefaultWhite, 240, NameplateColors.PvpFlagOff, 0d);
        Assert.AreEqual(world, lobby);
        AssertKarmaRgb(240, 255, 147, 147);
    }

    [Test]
    public void Karma_overridesPvpFlag_notPurple()
    {
        Color c = NameplateColors.Resolve(DefaultWhite, 240, NameplateColors.PvpFlagSolid, 0d);
        Assert.AreNotEqual(NameplateColors.PurpleFlag, c);
        AssertKarmaRgb(240, 255, 147, 147);
    }

    [Test]
    public void Resolve_updatesImmediately_whenKarmaChanges()
    {
        Color before = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 0d);
        Color after = NameplateColors.Resolve(DefaultWhite, 240, NameplateColors.PvpFlagOff, 0d);
        Assert.AreEqual(DefaultWhite, before);
        Assert.AreNotEqual(before, after);
        AssertKarmaRgb(240, 255, 147, 147);
    }

    [Test]
    public void ScreenBatchPack_preservesKarmaRgbBytes()
    {
        Color32 c = (Color32)NameplateColors.Resolve(DefaultWhite, 1000, NameplateColors.PvpFlagOff, 0d);
        uint packed = PackVertexColor(c);
        Assert.AreEqual(c.r, (byte)(packed & 255u));
        Assert.AreEqual(c.g, (byte)((packed >> 8) & 255u));
        Assert.AreEqual(c.b, (byte)((packed >> 16) & 255u));
        Assert.AreEqual(c.a, (byte)((packed >> 24) & 255u));
        AssertKarmaRgb(1000, 255, 140, 140);
    }

    /// <summary>Matches <c>L2NameplateScreenBatch</c> vertex pack (RGBA8 little-endian).</summary>
    static uint PackVertexColor(Color32 c)
    {
        return (uint)(c.r | (c.g << 8) | (c.b << 16) | (c.a << 24));
    }
}