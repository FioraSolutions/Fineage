using System.IO;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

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
    public void QuestRadarHudShowsRotatesAndHidesCentreQuestArrow()
    {
        var settings = ScriptableObject.CreateInstance<PanelSettings>();
        settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        var uiGo = new GameObject("radar-hud-ui");
        var doc = uiGo.AddComponent<UIDocument>();
        doc.panelSettings = settings;
        L2GameUI ui = uiGo.AddComponent<L2GameUI>();
        MethodInfo awake = typeof(L2GameUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(awake, "L2GameUI.Awake");
        awake.Invoke(ui, null);

        var heroGo = new GameObject("radar-hud-hero");
        PlayerEntity hero = heroGo.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = 1 };
        heroGo.transform.position = Vector3.zero;
        // Face Unity -X = L2 north, so camera-forward angle is 0.
        heroGo.transform.rotation = Quaternion.LookRotation(Vector3.left);
        PlayerEntity previous = DomainPacketServices.LocalPlayer;
        DomainPacketServices.Bind(localPlayer: hero);

        QuestRadarHud hud = uiGo.AddComponent<QuestRadarHud>();
        MethodInfo late = typeof(QuestRadarHud).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(late, "QuestRadarHud.LateUpdate");
        QuestTargetService.Reset();
        try
        {
            Assert.IsNotNull(doc.rootVisualElement, "UIDocument rootVisualElement is null in EditMode.");
            late.Invoke(hud, null);
            VisualElement arrow = doc.rootVisualElement.Q<VisualElement>("RadarQuestArrow");
            Assert.IsNotNull(arrow, "RadarQuestArrow was not created by QuestRadarHud");
            Assert.AreEqual(DisplayStyle.None, arrow.style.display.value, "arrow hidden with no quest target");

            Vector3 playerL2 = VectorUtils.ConvertPosUnityToL2j(heroGo.transform.position);
            QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
            {
                QuestId = 1,
                Show = true,
                X = Mathf.RoundToInt(playerL2.x + 4000f),
                Y = Mathf.RoundToInt(playerL2.y),
                Z = Mathf.RoundToInt(playerL2.z),
            });
            late.Invoke(hud, null);
            Assert.AreEqual(DisplayStyle.Flex, arrow.style.display.value, "arrow shown when a quest target is set");
            Assert.AreEqual(90f, arrow.style.rotate.value.angle.value, 0.5f, "target east of a north-facing view points right");

            // Teleport the player east of the target: arrow flips to the west.
            Vector3 eastUnity = VectorUtils.ConvertPosToUnity(new Vector3(playerL2.x + 8000f, playerL2.y, playerL2.z));
            heroGo.transform.position = eastUnity;
            late.Invoke(hud, null);
            Assert.AreEqual(DisplayStyle.Flex, arrow.style.display.value);
            float flipped = arrow.style.rotate.value.angle.value;
            Assert.AreEqual(-90f, flipped, 0.5f, "after teleport past the target the arrow points left");

            // Stand on the target: zero distance hides the arrow without NaN.
            heroGo.transform.position = VectorUtils.ConvertPosToUnity(new Vector3(playerL2.x + 4000f, playerL2.y, playerL2.z));
            late.Invoke(hud, null);
            Assert.AreEqual(DisplayStyle.None, arrow.style.display.value, "arrow hidden when the player stands on the target");

            heroGo.transform.position = Vector3.zero;
            QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg { QuestId = 0, Show = false, X = 0, Y = 0, Z = 0 });
            late.Invoke(hud, null);
            Assert.AreEqual(DisplayStyle.None, arrow.style.display.value, "arrow hidden after the target is cleared");
        }
        finally
        {
            QuestTargetService.Reset();
            DomainPacketServices.Bind(localPlayer: previous);
            Object.DestroyImmediate(heroGo);
            Object.DestroyImmediate(uiGo);
            Object.DestroyImmediate(settings);
        }
    }

    [Test]
    public void QuestBlipClampsToRimBeyondRadarRange()
    {
        Assert.AreEqual(0.5f, QuestRadarOrientation.QuestBlipRadiusFraction(2000f, 4000f), 0.0001f);
        Assert.AreEqual(1f, QuestRadarOrientation.QuestBlipRadiusFraction(9000f, 4000f), 0.0001f);
        Assert.AreEqual(4000f, QuestTargetService.RadarRadiusUu);
    }

    [Test]
    public void NorthMarkUsesWhiteTextureTintedRedAtNativeQuad()
    {
        Assert.AreEqual(16f, QuestRadarLayout.NorthTexturePx);
        Assert.AreEqual(16f, QuestRadarLayout.NorthPx, "native 16x16 radar_n quad (#2933)");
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
                Assert.IsTrue(c.r > 200 && c.g > 200 && c.b > 200, "Interlude radar_n texture is white, got " + c);
            }
            Assert.Greater(opaque, 0);
        }

        Assert.Greater(QuestRadarLayout.NorthTintColor.r, 0.9f);
        Assert.Less(QuestRadarLayout.NorthTintColor.g, 0.1f);

        string hud = ReadAsset("Scripts/UI/Game/Quest/QuestRadarHud.cs");
        StringAssert.Contains("QuestRadarLayout.NorthTintColor", hud,
            "north mark is retail red via tint on the white radar_n texture");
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

        string layout = ReadAsset("Scripts/UI/Game/TargetWindow.Layout.cs");
        StringAssert.Contains("PledgeAllianceControlNames", layout);
        StringAssert.Contains("ApplyLayout", layout);
        StringAssert.DoesNotContain("RetailHiddenControls", layout);

        string core = ReadAsset("Scripts/UI/Game/TargetWindow.Ui.Core.cs");
        StringAssert.Contains("BindTarget(targetData)", core);
    }

    [Test]
    public void PledgeTextFallsBackToNoClanAndNoAlliance()
    {
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);
        table.Initialize();
        FineageLocalization.EnsureLoaded();

        TargetWindow.ResolvePledgeText(0, NetClanBook.Shared, out string clan, out string ally);
        Assert.AreEqual(TargetWindow.ResolveNoClanPlaceholder(), clan);
        Assert.AreEqual(TargetWindow.ResolveNoAlliancePlaceholder(), ally);

        TargetWindow.ResolvePledgeText(987654, NetClanBook.Shared, out clan, out ally);
        Assert.AreEqual(TargetWindow.ResolveNoClanPlaceholder(), clan, "unknown clan id has no cached name");
        Assert.AreEqual(TargetWindow.ResolveNoAlliancePlaceholder(), ally);
    }

    [Test]
    public void RadarControlSetsUpdatesAfterTeleportAndClearsQuestArrowTarget()
    {
        QuestTargetService.Reset();
        try
        {
            float faceNorth = QuestRadarOrientation.CameraForwardAngleRad(Vector3.left);

            QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
            {
                QuestId = 1,
                Show = true,
                X = 5000,
                Y = 2000,
                Z = 0,
            });
            Assert.IsTrue(QuestTargetService.TryArrowTarget(out QuestTarget target));

            Assert.IsTrue(QuestRadarOrientation.TryComputeArrowRotationDegrees(
                1000f, 2000f, target.X, target.Y, faceNorth, out float beforeTeleport));
            Assert.AreEqual(90f, beforeTeleport, 0.001f);

            // After teleport east of target, arrow flips immediately to West (-90 deg).
            Assert.IsTrue(QuestRadarOrientation.TryComputeArrowRotationDegrees(
                9000f, 2000f, target.X, target.Y, faceNorth, out float afterTeleport));
            Assert.AreEqual(-90f, afterTeleport, 0.001f);

            // Teleporting directly onto target hides arrow without NaN.
            Assert.IsFalse(QuestRadarOrientation.TryComputeArrowRotationDegrees(
                target.X, target.Y, target.X, target.Y, faceNorth, out float atTarget));
            Assert.IsFalse(float.IsNaN(atTarget));

            // RadarControl hide at (0,0,0) clears all server targets.
            QuestTargetService.ApplyRadarControl(new QuestDirectionNetMsg
            {
                QuestId = 0,
                Show = false,
                X = 0,
                Y = 0,
                Z = 0,
            });
            Assert.IsFalse(QuestTargetService.TryArrowTarget(out _));
        }
        finally
        {
            QuestTargetService.Reset();
        }
    }

    [Test]
    public void VisibleSelfSilhouetteFromTexturePixelsIsCentredHorizontallyWithFeetOnSharedCentre()
    {
        string path = System.IO.Path.Combine(UnityEngine.Application.dataPath, "Resources/Data/UI/Map/Radar/radar_myself.png");
        Assert.IsTrue(System.IO.File.Exists(path), path);
        var tex = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, false);
        Assert.IsTrue(tex.LoadImage(System.IO.File.ReadAllBytes(path)), "decode radar_myself.png");
        UnityEngine.Color32[] pixels = tex.GetPixels32();
        int w = tex.width;
        int h = tex.height;
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].a <= 16)
                    continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        Assert.GreaterOrEqual(maxX, 0, "radar_myself.png has no visible pixels");
        UnityEngine.Object.DestroyImmediate(tex);

        // GetPixels32 rows start at the bottom; PNG rows start at the top.
        float visCenterTexX = (minX + maxX + 1) * 0.5f;
        float visCenterTexYFromTop = h - (minY + maxY + 1) * 0.5f;

        QuestRadarLayout.SelfRect(QuestRadarLayout.ContainerPx, out float left, out float top, out float size);
        float visibleCenterX = left + visCenterTexX / w * size;
        float visibleCenterY = top + visCenterTexYFromTop / h * size;
        float center = QuestRadarLayout.CenterPx(QuestRadarLayout.ContainerPx);
        Assert.AreEqual(center, visibleCenterX, 0.05f, "visible silhouette centre X from texture pixels");
        // #2933: the bottom edge of the 16x16 image (feet pivot) sits on the radar centre; the visible feet
        // (rows 13..14) end about 1 px above that edge.
        Assert.AreEqual(center, top + size, 0.05f, "bottom edge of radar_myself image on shared centre (#2933)");
        Assert.LessOrEqual(visibleCenterY, center, "silhouette is drawn above the radar centre");
    }
}
