using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// HUD chrome must resolve Interlude CH3 textures and must not reference HF frame packages.
/// </summary>
public sealed class InterludeHudSkinEditModeTests
{
    [Test]
    public void Catalog_textures_load_and_are_not_high_five_chrome()
    {
        foreach (InterludeHudWindowEntry entry in InterludeHudWindowCatalog.AllEntries())
        {
            Assert.IsFalse(string.IsNullOrEmpty(entry.XdatName));

            for (int i = 0; i < entry.TextureResourcePaths.Length; i++)
            {
                string path = entry.TextureResourcePaths[i];
                Assert.IsFalse(
                    InterludeHudWindowCatalog.IsHighFiveChromeResourcePath(path),
                    entry.XdatName + " must not reference HF chrome path '" + path + "'.");

                Texture2D tex = Resources.Load<Texture2D>(path);
                Assert.IsNotNull(
                    tex,
                    entry.XdatName + " missing Resources texture '" + path + "'.");
            }
        }
    }

    [Test]
    public void Skin_pipeline_bans_windows_df_on_hud_entries()
    {
        var offenders = new List<string>();
        foreach (InterludeHudWindowEntry entry in InterludeHudWindowCatalog.AllEntries())
        {
            for (int i = 0; i < entry.TextureResourcePaths.Length; i++)
            {
                string path = entry.TextureResourcePaths[i];
                if (path.Contains("Windows_DF") || path.Contains("Frame_DF"))
                    offenders.Add(entry.XdatName + ": " + path);
            }
        }

        CollectionAssert.IsEmpty(
            offenders,
            "HUD catalog still lists later-chronicle frame textures.");
    }

    [Test]
    public void Vertical_column_keeps_the_authored_smallwindow_plate_trio()
    {
        // The vertical shortcut's UXML column is the original's authored top bar, and it is already
        // rotated 90° by USS. It therefore keeps the plate trio; routing it through the -90° frame
        // rail would cancel that rotation and lay the strip flat.
        Assert.AreEqual(InterludeHudWindowCatalog.SmallWndBack1, L2InterludeHudVerticalFrame.TopResource);
        Assert.AreEqual(InterludeHudWindowCatalog.SmallWndBack2, L2InterludeHudVerticalFrame.CenterResource);
        Assert.AreEqual(InterludeHudWindowCatalog.SmallWndBack3Ex, L2InterludeHudVerticalFrame.BottomResource);

        // The horizontal shortcut drag gutter borrows the small-window chrome the XDAT windows paint.
        Assert.AreEqual(
            InterludeSmallWndLeftRail.ChromeTexturePath,
            L2InterludeHudVerticalFrame.DragRailResource);

        foreach (string path in new[]
                 {
                     L2InterludeHudVerticalFrame.TopResource,
                     L2InterludeHudVerticalFrame.CenterResource,
                     L2InterludeHudVerticalFrame.BottomResource,
                     L2InterludeHudVerticalFrame.DragRailResource,
                 })
        {
            Assert.IsFalse(
                InterludeHudWindowCatalog.IsHighFiveChromeResourcePath(path),
                "later-chronicle chrome must not back the HUD rail: " + path);
            Assert.IsNotNull(
                Resources.Load<Texture2D>(path),
                "HUD rail texture must exist: " + path);
        }
    }

    [Test]
    public void Hud_hosts_repaint_the_same_rail_the_xdat_windows_use()
    {
        // The skillbar drag column and the buff tray are UXML hosts with no extracted plate height,
        // so they must go through the shared measured rail rather than a per-panel 3-slice column.
        var host = new VisualElement();
        host.style.width = 15f;
        host.style.height = 320f;

        Assert.IsTrue(
            L2InterludeHudVerticalFrame.PaintHostRail(host, nameof(Hud_hosts_repaint_the_same_rail_the_xdat_windows_use)),
            "shared rail must paint on a measured UXML host");

        VisualElement rail = host.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(rail, "host must carry the shared rail");
        Assert.AreEqual(15f, rail.style.width.value.value, 0.01f, "rail fills the host gutter");

        VisualElement band = rail.Q(InterludeSmallWndLeftRail.BandName);
        Assert.IsNotNull(band, "rail band");
        Assert.AreEqual(-90f, band.style.rotate.value.angle.value, 0.01f, "band is the strip turned vertical");
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.TopCapName), "top gold cap");
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.BottomCapName), "bottom gold cap");
        Assert.IsNotNull(band.Q(InterludeSmallWndLeftRail.BodyName), "blue bevel body");
    }

    [Test]
    public void Host_rail_follows_a_gutter_that_grows_after_the_first_paint()
    {
        // The horizontal skillbar builds its slots after the chrome is painted, so the drag gutter it
        // hands the rail is narrower than the final one. The rail used to keep that first number and
        // left an uncovered strip of panel between the rail and the plate — the gap the player saw.
        // The tracker must decide to repaint when the host's width changes, not only its height.
        var host = new VisualElement();
        host.style.height = 46f;
        host.style.width = 12f;

        Assert.IsTrue(
            L2InterludeHudVerticalFrame.PaintHostRail(host, nameof(Host_rail_follows_a_gutter_that_grows_after_the_first_paint)),
            "shared rail must paint on a measured UXML host");

        VisualElement rail = host.Q(InterludeSmallWndLeftRail.ElementName);
        Assert.IsNotNull(rail, "host must carry the shared rail");
        Assert.AreEqual(12f, rail.style.width.value.value, 0.01f, "rail starts at the first gutter");

        // The rule the tracker runs on: a wider gutter must repaint, a taller host still must, and an
        // unchanged box must not (that would loop on its own layout events).
        Assert.IsTrue(
            InterludeSmallWndLeftRail.NeedsRepaint(12f, 46f, 17f, 46f),
            "a wider gutter must repaint so the rail reaches the plate");
        Assert.IsTrue(
            InterludeSmallWndLeftRail.NeedsRepaint(17f, 46f, 17f, 92f),
            "a taller host must repaint to move the gold caps");
        Assert.IsFalse(
            InterludeSmallWndLeftRail.NeedsRepaint(17f, 46f, 17f, 46f),
            "an unchanged box must not repaint");
    }

    [Test]
    public void Gold_cap_keeps_the_authored_4px_corner_instead_of_stretching_it()
    {
        // Regression guard: the rail cap is the 4 px gold corner authored at each end of the FrameBack
        // strip. Sizing the slice to CapLength while painting the whole 16 px texture stretched the
        // gold across the cap and washed it out — the "gold border missing" the player saw.
        Assert.AreEqual(4f, InterludeSmallWndLeftRail.CapLength, 0.01f, "cap = authored gold corner");

        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "TargetStatusWnd"));
        // The rail belongs to the window, not to the plate: TargetStatusWnd.uc SetFrameSize /
        // PartyWnd.uc SetResizeFrameSize ask the client for one frame down the whole window, so the
        // rail hangs off the window root and its length follows the live window height.
        VisualElement band = host
            .Q(InterludeSmallWndLeftRail.ElementName)
            .Q(InterludeSmallWndLeftRail.BandName);

        foreach (string capName in new[]
                 {
                     InterludeSmallWndLeftRail.TopCapName,
                     InterludeSmallWndLeftRail.BottomCapName,
                 })
        {
            VisualElement cap = band.Q(capName);
            Assert.IsNotNull(cap, capName + " must exist");
            Texture2D texture = cap.style.backgroundImage.value.texture;
            Assert.IsNotNull(texture, capName + " must be painted from a FrameBack texture");
            Assert.AreEqual(
                texture.width,
                cap.style.backgroundSize.value.x.value,
                0.01f,
                capName + " must draw the strip 1:1 and crop, never stretch it");
            Assert.AreEqual(
                InterludeSmallWndLeftRail.BevelDepth,
                cap.style.backgroundSize.value.y.value,
                0.01f,
                capName + " keeps the authored 20 rows of bevel");
        }
    }

    [Test]
    public void Chat_input_rect_matches_extracted_edit_box()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        var host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "ChatWnd"));
        VisualElement edit = host.Q("ChatEditBox");
        Assert.IsNotNull(edit);
        Assert.AreEqual(39f, edit.style.left.value.value, 0.01f);
        Assert.AreEqual(165f, edit.style.top.value.value, 0.01f);
        Assert.AreEqual(303f, edit.style.width.value.value, 0.01f);
        Assert.AreEqual(16f, edit.style.height.value.value, 0.01f);
        Assert.AreEqual(100, InterludeWindowLayout.ControlMaxLength("ChatWnd", "ChatEditBox"));
        Button all = host.Q<Button>("ChatTabCtrl_NormalChat");
        Assert.IsNotNull(all);
        Assert.AreEqual("All", all.text);
        Assert.AreEqual(64f, all.style.width.value.value, 0.01f);
        Assert.AreEqual(23f, all.style.height.value.value, 0.01f);
    }
}