using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2470 radar heading arrow + north mark, #2221 quest push pin on the map, #2469 TargetStatusWnd
/// clan / alliance expander for a self target. Sources: Interlude <c>RadarContainerWnd</c> /
/// <c>L2UI_CH3.Radar.*</c>, <c>L2UI_CH3.Minimap.mapicon_mark</c>, <c>TargetStatusWnd.uc</c> HandleTargetUpdate.
/// </summary>
public sealed class RadarMapPinSelfTargetEditModeTests
{
    static string ReadAsset(string relative)
    {
        string path = Path.Combine(Application.dataPath, relative);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        return File.ReadAllText(path);
    }

    [Test]
    public void HeadingArrowIsFixedUpAndAlwaysDrawn()
    {
        Assert.AreEqual(0f, QuestRadarOrientation.HeadingArrowRotationDegrees);

        string hud = ReadAsset("Scripts/UI/Game/Quest/QuestRadarHud.cs");
        StringAssert.Contains("QuestRadarOrientation.HeadingArrowRotationDegrees", hud,
            "radar_arrow must use the fixed heading rotation");
        StringAssert.DoesNotContain("TargetArrowRotationDegrees", hud,
            "radar_arrow must not turn toward the quest target");
        int lateStart = hud.IndexOf("void LateUpdate");
        string late = hud.Substring(lateStart, hud.IndexOf("void ApplyBackRotation") - lateStart);
        StringAssert.DoesNotContain("_arrow.style.display = DisplayStyle.None", late,
            "radar_arrow is the heading arrow and stays visible without a quest");
    }

    [Test]
    public void QuestBlipClampsToRimBeyondRadarRange()
    {
        Assert.AreEqual(0.5f, QuestRadarOrientation.QuestBlipRadiusFraction(2000f, 4000f), 0.0001f);
        Assert.AreEqual(1f, QuestRadarOrientation.QuestBlipRadiusFraction(9000f, 4000f), 0.0001f);
        Assert.AreEqual(4000f, QuestTargetService.RadarRadiusUu);
    }

    [Test]
    public void NorthMarkIsOriginalWhiteTextureAt16Quad()
    {
        Assert.AreEqual(16f, QuestRadarLayout.NorthPx, "radar_n quad is the original 16x16 texture (glyph 11x11 inside)");
        Assert.AreEqual("Data/UI/Map/Radar/radar_n", QuestRadarLayout.ResourcePath(QuestRadarLayout.Part.North));

        var tex = Resources.Load<Texture2D>("Data/UI/Map/Radar/radar_n");
        Assert.IsNotNull(tex, "radar_n texture missing");
        Assert.AreEqual(16, tex.width);
        Assert.AreEqual(16, tex.height);
        if (tex.isReadable)
        {
            Color32[] px = tex.GetPixels32();
            int opaque = 0;
            foreach (Color32 c in px)
            {
                if (c.a < 128)
                    continue;
                opaque++;
                Assert.IsTrue(c.r > 200 && c.g > 200 && c.b > 200, "Interlude radar_n is white, got " + c);
            }
            Assert.Greater(opaque, 0);
        }

        string hud = ReadAsset("Scripts/UI/Game/Quest/QuestRadarHud.cs");
        StringAssert.DoesNotContain("_north.style.unityBackgroundImageTintColor = new", hud,
            "north mark must keep the original texture colour");
    }

    [Test]
    public void MapQuestMarkIsOriginalPushPinAnchoredByNeedleTip()
    {
        Assert.AreEqual("Data/UI/Map/mapicon_mark", MapWindow.QuestPinTexture);
        Assert.AreEqual(32f, MapWindow.QuestPinSizePx);

        var tex = Resources.Load<Texture2D>(MapWindow.QuestPinTexture);
        Assert.IsNotNull(tex, "mapicon_mark texture missing from Resources");
        Assert.AreEqual(32, tex.width);
        Assert.AreEqual(32, tex.height);

        Assert.That(MapWindow.QuestPinTipXPx, Is.InRange(0f, 6f), "needle tip is at the lower left of mapicon_mark");
        Assert.That(MapWindow.QuestPinTipYPx, Is.InRange(24f, 28f));

        string loc = ReadAsset("Scripts/UI/Game/Map/MapWindow.Loc.cs");
        StringAssert.DoesNotContain("QuestPinTexture = \"Data/UI/Map/Radar/radar_target\"", loc,
            "the map quest mark must not be the radar red dot");
        StringAssert.Contains("q.x - QuestPinTipXPx", loc);
        StringAssert.Contains("q.y - QuestPinTipYPx", loc);
    }

    [Test]
    public void SelfAndPlayerTargetsUseTheClanAllianceExpander()
    {
        var self = new EntityIdentity { EntityType = EntityType.User, Owned = true };
        var other = new EntityIdentity { EntityType = EntityType.Player };
        var mob = new EntityIdentity { EntityType = EntityType.Monster };
        Assert.IsTrue(TargetWindow.IsPlayerTarget(self), "self target is a player target in TargetStatusWnd.uc");
        Assert.IsTrue(TargetWindow.IsPlayerTarget(other));
        Assert.IsFalse(TargetWindow.IsPlayerTarget(mob));
        Assert.IsFalse(TargetWindow.IsPlayerTarget(null));

        string hidden = ReadAsset("Scripts/UI/Game/TargetWindow.Ui.Helpers.cs");
        int start = hidden.IndexOf("RetailHiddenControls =");
        int end = hidden.IndexOf("};", start);
        string list = hidden.Substring(start, end - start);
        StringAssert.DoesNotContain("\"txtPledge\"", list);
        StringAssert.DoesNotContain("\"txtPledgeName\"", list);
        StringAssert.DoesNotContain("\"txtAlliance\"", list);
        StringAssert.DoesNotContain("\"txtPledgeAllianceName\"", list);

        string core = ReadAsset("Scripts/UI/Game/TargetWindow.Ui.Core.cs");
        StringAssert.Contains("BindPledge(targetData)", core);
    }

    [Test]
    public void PledgeTextFallsBackToNoClanAndNoAlliance()
    {
        TargetWindow.ResolvePledgeText(0, NetClanBook.Shared, out string clan, out string ally);
        Assert.AreEqual(TargetWindow.NoClanText, clan);
        Assert.AreEqual(TargetWindow.NoAllianceText, ally);

        TargetWindow.ResolvePledgeText(987654, NetClanBook.Shared, out clan, out ally);
        Assert.AreEqual(TargetWindow.NoClanText, clan, "unknown clan id has no cached name");
        Assert.AreEqual(TargetWindow.NoAllianceText, ally);
    }
}
