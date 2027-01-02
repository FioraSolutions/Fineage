using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2965: PK overhead name tint matches Interlude DetailStatusWnd criminal-rate RGB.
/// </summary>
public sealed class PkKarmaNameplate2965EditModeTests
{
    static readonly Color DefaultWhite = Color.white;

    static MethodInfo LobbyResolveNameColor =>
        typeof(LobbyNameplatesManager).GetMethod("ResolveNameColor", BindingFlags.Instance | BindingFlags.NonPublic);

    static MethodInfo ScreenBatchPackColor =>
        typeof(L2NameplateScreenBatch).GetMethod("PackColor", BindingFlags.Static | BindingFlags.NonPublic);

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

    static Color ResolveLobbyNameColor(int karma)
    {
        var go = new GameObject("PkKarma2965-lobby-test");
        try
        {
            var mgr = go.AddComponent<LobbyNameplatesManager>();
            Assert.NotNull(LobbyResolveNameColor, "LobbyNameplatesManager.ResolveNameColor");
            return (Color)LobbyResolveNameColor.Invoke(mgr, new object[] { karma });
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Karma0_doesNotResolveRgb()
    {
        Assert.IsFalse(NameplateColors.TryResolveKarmaRgb(0, out _, out _, out _));
        Assert.AreEqual(DefaultWhite, NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 0d));
    }

    [Test]
    public void Karma1_matchesDetailStatusWnd_clampFloor()
    {
        AssertKarmaRgb(1, 255, 155, 155);
    }

    [Test]
    public void Karma100_matchesDetailStatusWnd_belowCrimRate()
    {
        AssertKarmaRgb(100, 255, 149, 149);
    }

    [Test]
    public void Karma200_matchesDetailStatusWnd()
    {
        AssertKarmaRgb(200, 255, 55, 55);
    }

    [Test]
    public void Karma240_matchesDetailStatusWnd()
    {
        AssertKarmaRgb(240, 255, 15, 15);
    }

    [Test]
    public void Karma255_matchesDetailStatusWnd_pureRed()
    {
        AssertKarmaRgb(255, 255, 0, 0);
    }

    [Test]
    public void Karma1000_matchesDetailStatusWnd_cap255()
    {
        AssertKarmaRgb(1000, 255, 0, 0);
    }

    [Test]
    public void Karma10000_matchesDetailStatusWnd_cap255()
    {
        AssertKarmaRgb(10000, 255, 0, 0);
    }

    [Test]
    public void LobbyNameColor_matchesWorld_forPkKarma()
    {
        const int karma = 240;
        Color world = NameplateColors.Resolve(DefaultWhite, karma, NameplateColors.PvpFlagOff, 0d);
        Color lobby = ResolveLobbyNameColor(karma);
        Assert.AreEqual(world, lobby);
        AssertKarmaRgb(karma, 255, 15, 15);
    }

    [Test]
    public void Karma_overridesPvpFlag_notPurple()
    {
        const int karma = 240;
        Color c = NameplateColors.Resolve(DefaultWhite, karma, NameplateColors.PvpFlagSolid, 0d);
        Assert.AreNotEqual(NameplateColors.PurpleFlag, c);
        AssertKarmaRgb(karma, 255, 15, 15);
    }

    [Test]
    public void Resolve_updatesImmediately_whenKarmaChanges()
    {
        Color before = NameplateColors.Resolve(DefaultWhite, 0, NameplateColors.PvpFlagOff, 0d);
        Color after = NameplateColors.Resolve(DefaultWhite, 200, NameplateColors.PvpFlagOff, 0d);
        Assert.AreEqual(DefaultWhite, before);
        Assert.AreNotEqual(before, after);
        AssertKarmaRgb(200, 255, 55, 55);
    }

    [Test]
    public void ScreenBatchPack_preservesKarmaRgbBytes()
    {
        Assert.NotNull(ScreenBatchPackColor, "L2NameplateScreenBatch.PackColor");
        Color32 c = (Color32)NameplateColors.Resolve(DefaultWhite, 255, NameplateColors.PvpFlagOff, 0d);
        uint packed = (uint)ScreenBatchPackColor.Invoke(null, new object[] { c });
        Assert.AreEqual(c.r, (byte)(packed & 255u));
        Assert.AreEqual(c.g, (byte)((packed >> 8) & 255u));
        Assert.AreEqual(c.b, (byte)((packed >> 16) & 255u));
        Assert.AreEqual(c.a, (byte)((packed >> 24) & 255u));
        AssertKarmaRgb(255, 255, 0, 0);
    }
}