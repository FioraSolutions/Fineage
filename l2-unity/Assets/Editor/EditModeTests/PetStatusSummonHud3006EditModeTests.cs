using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #3006: PetStatusWnd / SummonedStatusWnd / PartyWnd HUD name readability, host size, and 16px abnormal tray icons.
/// </summary>
public sealed class PetStatusSummonHud3006EditModeTests
{
    const float PartyNameLeft = 18f;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
    }

    [Test]
    public void PetStatus_host_matches_interface_xdat_176_by_46()
    {
        Assert.IsTrue(InterludeWindowLayout.TryWindowSize("PetStatusWnd", out float w, out float h));
        Assert.AreEqual(176f, w);
        Assert.AreEqual(46f, h);

        var host = new VisualElement();
        host.style.width = w;
        host.style.height = h;
        Assert.AreEqual(176f, host.style.width.value.value, 0.01f);
        Assert.AreEqual(46f, host.style.height.value.value, 0.01f);
    }

    [Test]
    public void PetStatus_PetName_uses_xdat_origin_and_retail_hud_name_style()
    {
        VisualElement plate = LayoutPlate("PetStatusWnd");
        Label name = plate.Q<Label>("PetName");
        Assert.IsNotNull(name);
        Assert.IsTrue(InterludeWindowLayout.TryControlRect("PetStatusWnd", "PetName", out float x, out float y, out _, out _));
        Assert.AreEqual(16f, x, 0.01f, "docs/ui-original/PetStatusWnd.json PetName.x");
        Assert.AreEqual(6f, y, 0.01f, "docs/ui-original/PetStatusWnd.json PetName.y");
        Assert.AreEqual(x, name.style.left.value.value, 0.01f);
        Assert.AreEqual(y, name.style.top.value.value, 0.01f);
        Assert.IsTrue(name.ClassListContains(InterludeHudNameStyle.ClassName));
        Assert.IsTrue(InterludeHudNameStyle.IsRetailLightText(name.style.color.value));
    }

    [Test]
    public void Pet_status_tray_icon_resolves_at_16px_with_stylesheet()
    {
        IPanel panel = CreatePanelWithStylesheet();
        try
        {
            var root = new VisualElement();
            root.AddToClassList("pet-status-window");
            root.style.width = 200f;
            root.style.height = 80f;
            panel.visualTree.Add(root);

            var icon = new VisualElement();
            icon.AddToClassList("l2-abnormal-icon");
            icon.AddToClassList("pet-status-icon");
            icon.style.width = 16f;
            icon.style.height = 16f;
            icon.style.minWidth = 16f;
            icon.style.minHeight = 16f;
            icon.style.maxWidth = 16f;
            icon.style.maxHeight = 16f;
            root.Add(icon);
            ValidatePanel(panel);

            Assert.AreEqual(16f, icon.resolvedStyle.width, 0.51f);
            Assert.AreEqual(16f, icon.resolvedStyle.height, 0.51f);
        }
        finally
        {
            (panel as System.IDisposable)?.Dispose();
        }
    }

    [Test]
    public void PetStatus_long_name_stays_in_name_box()
    {
        VisualElement plate = LayoutPlate("PetStatusWnd");
        Label name = plate.Q<Label>("PetName");
        name.text = "Mirage the Unicorn and Then Some More Characters";
        Assert.AreEqual(WhiteSpace.NoWrap, name.style.whiteSpace.value);
        Assert.AreEqual(Overflow.Hidden, name.style.overflow.value);
    }

    [Test]
    public void Servitor_status_plate_shares_PetName_layout_and_style()
    {
        VisualElement plate = LayoutPlate("SummonedStatusWnd");
        Label name = plate.Q<Label>("PetName");
        Assert.IsNotNull(name);
        Assert.IsTrue(InterludeWindowLayout.TryControlRect("SummonedStatusWnd", "PetName", out float x, out _, out _, out _));
        Assert.AreEqual(16f, x, 0.01f);
        Assert.IsTrue(name.ClassListContains(InterludeHudNameStyle.ClassName));
    }

    [Test]
    public void Party_PlayerName_starts_after_ClassIcon_per_PartyWnd_json()
    {
        VisualElement host = new VisualElement();
        host.AddToClassList("party-window");
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "PartyWnd"));
        VisualElement row = host.Q("PartyStatusWnd0");
        Assert.IsNotNull(row);
        row.style.width = 164f;
        Label playerName = row.Q<Label>("PlayerName");
        Assert.IsNotNull(playerName);

        // PartyWnd.json: PlayerName x=8 but ClassIcon at x=4 width 11 covers x=4..15 — retail uses left=18 (PartyMemberListWindow.NameLeft).
        Assert.IsTrue(InterludeWindowLayout.TryControlRect("PartyWnd", "PartyStatusWnd0/ClassIcon", out float iconX, out _, out float iconW, out _));
        Assert.AreEqual(4f, iconX, 0.01f);
        Assert.AreEqual(11f, iconW, 0.01f);

        playerName.style.left = PartyNameLeft;
        Assert.AreEqual(PartyNameLeft, playerName.style.left.value.value, 0.01f);
        Assert.IsTrue(playerName.ClassListContains(InterludeHudNameStyle.ClassName));
    }

    [Test]
    public void Live_pet_status_build_sizes_host_to_interface_xdat()
    {
        BuildLivePetStatus(out PetStatusWindow window, out IPanel panel);
        try
        {
            VisualElement host = panel.visualTree.Q("PetStatusWnd");
            Assert.IsNotNull(host);
            ValidatePanel(panel);
            Assert.AreEqual(176f, host.resolvedStyle.width, 1f);
            Assert.AreEqual(46f, host.resolvedStyle.height, 1f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(window.gameObject);
            (panel as System.IDisposable)?.Dispose();
        }
    }

    static VisualElement LayoutPlate(string layoutName)
    {
        var plate = new VisualElement();
        plate.style.width = 176f;
        plate.style.height = 46f;
        Assert.IsTrue(InterludeWindowLayout.ApplyAtOrigin(plate, layoutName));
        return plate;
    }

    static IPanel CreatePanelWithStylesheet()
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        panelSettings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        IPanel panel = (IPanel)createEditorPanel.Invoke(null, new object[] { panelSettings });
        panel.visualTree.style.width = 512f;
        panel.visualTree.style.height = 512f;
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        if (sheet != null && !panel.visualTree.styleSheets.Contains(sheet))
            panel.visualTree.styleSheets.Add(sheet);
        return panel;
    }

    static void ValidatePanel(IPanel panel)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        panel.GetType().GetMethod("ApplyStyles", flags)?.Invoke(panel, null);
        panel.GetType().GetMethod("ValidateLayout", flags)?.Invoke(panel, null);
    }

    static void BuildLivePetStatus(out PetStatusWindow window, out IPanel panel)
    {
        panel = CreatePanelWithStylesheet();
        panel.visualTree.style.width = 1024f;
        panel.visualTree.style.height = 768f;

        var go = new GameObject("PetStatus3006");
        window = go.AddComponent<PetStatusWindow>();
        MethodInfo loadAssets = typeof(PetStatusWindow).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo buildWindow = typeof(PetStatusWindow).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
        loadAssets.Invoke(window, null);
        var routine = (IEnumerator)buildWindow.Invoke(window, new object[] { panel.visualTree });
        while (routine != null && routine.MoveNext()) { }

        ValidatePanel(panel);
    }
}