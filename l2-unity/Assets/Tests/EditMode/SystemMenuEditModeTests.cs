using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>System Menu catalog, xdat docs, textures, USS, and shared hotkey/input contracts.</summary>
public sealed class SystemMenuEditModeTests
{
    [Test]
    public void Catalog_lists_seven_interlude_rows_in_order()
    {
        var ids = SystemMenuCatalog.Entries.Select(e => e.Id).ToArray();
        Assert.AreEqual(7, ids.Length);
        Assert.AreEqual(
            new[]
            {
                SystemMenuItemId.Community,
                SystemMenuItemId.Macro,
                SystemMenuItemId.Help,
                SystemMenuItemId.Petition,
                SystemMenuItemId.Options,
                SystemMenuItemId.Restart,
                SystemMenuItemId.ExitGame,
            },
            ids);
    }

    [Test]
    public void Catalog_row_names_are_unique()
    {
        var names = SystemMenuCatalog.Entries.Select(e => e.RowName).ToList();
        Assert.AreEqual(names.Count, names.Distinct().Count());
    }

    [Test]
    public void Options_open_state_does_not_increment_open_count_on_close_toggle()
    {
        var state = new OptionsPanelOpenState();
        Assert.IsTrue(state.Toggle());
        Assert.IsTrue(state.IsOpen);
        Assert.AreEqual(1, state.OpenCount);

        Assert.IsFalse(state.Toggle());
        Assert.IsFalse(state.IsOpen);
        Assert.AreEqual(1, state.OpenCount);
    }

    [Test]
    public void Inputs_define_alt_composites_for_system_community_macro_and_menu_panel()
    {
        string path = Path.Combine(
            Application.dataPath,
            "Scripts/Input/Inputs.inputactions");
        string json = File.ReadAllText(path);

        Assert.That(json, Does.Contain("\"name\": \"Alt+X\""));
        Assert.That(json, Does.Contain("\"action\": \"SystemMenu\""));
        Assert.That(json, Does.Contain("\"name\": \"Alt+B\""));
        Assert.That(json, Does.Contain("\"action\": \"CommunityBoard\""));
        Assert.That(json, Does.Contain("\"name\": \"Alt+R\""));
        Assert.That(json, Does.Contain("\"action\": \"Macro\""));
        Assert.That(json, Does.Contain("\"name\": \"Alt+T\""));
        Assert.That(json, Does.Contain("\"action\": \"CharacterStatus\""));
        Assert.That(json, Does.Contain("\"name\": \"Alt+V\""));
        Assert.That(json, Does.Contain("\"action\": \"Inventory\""));
        Assert.That(json, Does.Contain("\"name\": \"Alt+M\""));
        Assert.That(json, Does.Contain("\"action\": \"Map\""));

        int xBindingIndex = json.IndexOf("\"path\": \"<Keyboard>/x\"", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(xBindingIndex, 0);
        Assert.That(json.Substring(xBindingIndex), Does.Contain("\"isPartOfComposite\": true"));
    }

    [Test]
    public void Game_ui_input_routes_system_menu_hotkeys_without_html_window_b_poll()
    {
        string gameUi = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/L2GameUI.Input.Core.cs"));
        Assert.That(gameUi, Does.Contain("input.OpenCommunityBoard"));
        Assert.That(gameUi, Does.Contain("SystemMenuCommands.OnCommunityHotkey"));
        Assert.That(gameUi, Does.Contain("input.OpenMacro"));
        Assert.That(gameUi, Does.Contain("SystemMenuCommands.OnMacroHotkey"));

        string htmlCore = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/Game/HtmlWindow.Core.cs"));
        Assert.That(htmlCore, Does.Not.Contain("Key.B"));
        Assert.That(htmlCore, Does.Not.Contain("RequestShowBoardCommand"));

        string htmlCommunity = File.ReadAllText(
            Path.Combine(Application.dataPath, "Scripts/UI/Game/HtmlWindow.Community.Helpers.cs"));
        Assert.That(htmlCommunity, Does.Contain("OnCommunityBoardHotkey"));
    }

    [Test]
    public void System_menu_window_uxml_declares_catalog_rows_without_legacy_close_button()
    {
        string uxml = File.ReadAllText(
            Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/Game/SystemMenuWindow.uxml"));
        foreach (SystemMenuCatalog.Entry entry in SystemMenuCatalog.Entries)
            Assert.That(uxml, Does.Contain("name=\"" + entry.RowName + "\""), () => "missing " + entry.RowName);
        Assert.That(uxml, Does.Not.Contain("CloseButton"), "Titlebar Close-Window-Button must come from InterludeWindowTitleChrome");
    }

    [Test]
    public void Docs_ui_original_exports_MenuWnd_SystemMenuWnd_and_textures_map()
    {
        string docsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/ui-original"));
        string menuJsonPath = Path.Combine(docsDir, "MenuWnd.json");
        string sysJsonPath = Path.Combine(docsDir, "SystemMenuWnd.json");
        string mapJsonPath = Path.Combine(docsDir, "textures-map.json");

        Assert.IsTrue(File.Exists(menuJsonPath), "Missing " + menuJsonPath);
        Assert.IsTrue(File.Exists(sysJsonPath), "Missing " + sysJsonPath);
        Assert.IsTrue(File.Exists(mapJsonPath), "Missing " + mapJsonPath);

        string menuJson = File.ReadAllText(menuJsonPath);
        Assert.That(menuJson, Does.Contain("\"width\": 173"));
        Assert.That(menuJson, Does.Contain("\"height\": 46"));

        string sysJson = File.ReadAllText(sysJsonPath);
        Assert.That(sysJson, Does.Contain("\"width\": 172"));
        Assert.That(sysJson, Does.Contain("\"height\": 295"));
        Assert.That(sysJson, Does.Contain("L2UI_CH3.SystemMenuWnd.systemmenu_back"));
        Assert.That(sysJson, Does.Contain("L2UI_CH3.MenuIcon.Menuicon4"));

        string mapJson = File.ReadAllText(mapJsonPath);
        Assert.That(mapJson, Does.Contain("L2UI_CH3.SystemMenuWnd.systemmenu_back"));
        Assert.That(mapJson, Does.Contain("L2UI_CH3.MenuIcon.Menuicon4"));
        for (int i = 1; i <= 7; i++)
        {
            Assert.That(mapJson, Does.Contain("L2UI_CH3.SystemMenuWnd.systemicon" + i));
            Assert.That(mapJson, Does.Contain("L2UI_CH3.SystemMenuWnd.systemicon" + i + "_over"));
            Assert.That(mapJson, Does.Contain("L2UI_CH3.SystemMenuWnd.systemicon" + i + "_down"));
        }
    }

    [Test]
    public void All_system_menu_textures_load_cleanly_at_exact_trimmed_dimensions()
    {
        Texture2D back = Resources.Load<Texture2D>(SystemMenuCatalog.BackTexturePath);
        Assert.IsNotNull(back, "Missing " + SystemMenuCatalog.BackTexturePath);
        Assert.AreEqual(172, back.width, "systemmenu_back width");
        Assert.AreEqual(275, back.height, "systemmenu_back height");

        Texture2D mini = Resources.Load<Texture2D>(SystemMenuCatalog.MinimizedIconPath);
        Assert.IsNotNull(mini, "Missing " + SystemMenuCatalog.MinimizedIconPath);
        Assert.AreEqual(32, mini.width, "Menuicon4 width");
        Assert.AreEqual(32, mini.height, "Menuicon4 height");

        foreach (SystemMenuCatalog.Entry entry in SystemMenuCatalog.Entries)
        {
            foreach (string path in new[] { entry.NormalIconPath, entry.OverIconPath, entry.DownIconPath })
            {
                Texture2D icon = Resources.Load<Texture2D>(path);
                Assert.IsNotNull(icon, "Missing " + path);
                Assert.AreEqual(36, icon.width, path + " width");
                Assert.AreEqual(36, icon.height, path + " height");
            }
        }
    }

    [Test]
    public void Uss_defines_exact_menu_and_system_menu_dimensions_without_obsolete_selectors()
    {
        string uss = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss"));

        Assert.That(uss, Does.Not.Contain(".system-menu-"), "Obsolete .system-menu-* selectors must be removed");
        AssertCssPx(uss, ".menu-window", "width", InterludeHudLeftFrameRail.MenuWndWidthPx);
        AssertCssPx(uss, ".menu-window", "height", InterludeHudLeftFrameRail.MenuWndHeightPx);
        AssertCssPx(uss, ".il-native-sysmenu-window", "width", SystemMenuCatalog.WindowWidthPx);
        AssertCssPx(uss, ".il-native-sysmenu-window", "height", SystemMenuCatalog.WindowHeightPx);
        AssertCssPx(uss, ".il-native-sysmenu-window", "bottom", InterludeHudLeftFrameRail.MenuWndHeightPx);
        AssertCssPx(uss, ".il-native-sysmenu-body", "width", SystemMenuCatalog.WindowWidthPx);
        AssertCssPx(uss, ".il-native-sysmenu-body", "height", SystemMenuCatalog.BodyHeightPx);
    }

    static void AssertCssPx(string uss, string selector, string property, float expectedPx)
    {
        Match block = Regex.Match(
            uss,
            Regex.Escape(selector) + @"\s*\{([^}]*)\}",
            RegexOptions.Singleline);
        Assert.IsTrue(block.Success, "Missing USS rule for " + selector);

        Match prop = Regex.Match(
            block.Groups[1].Value,
            @"(?:^|[\s;])" + Regex.Escape(property) + @"\s*:\s*([0-9.]+)px\s*;");
        Assert.IsTrue(prop.Success, "Missing " + property + " in " + selector);

        float actual = float.Parse(prop.Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.AreEqual(expectedPx, actual, 0.01f, selector + " " + property);
    }
}
