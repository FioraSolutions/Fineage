using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>System Menu catalog, options toggle, and shared hotkey/input contracts (#2266).</summary>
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
    public void Inputs_define_alt_composites_for_system_community_and_macro()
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
    public void System_menu_window_uxml_declares_catalog_rows()
    {
        string uxml = File.ReadAllText(
            Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/Game/SystemMenuWindow.uxml"));
        foreach (SystemMenuCatalog.Entry entry in SystemMenuCatalog.Entries)
            Assert.That(uxml, Does.Contain("name=\"" + entry.RowName + "\""), () => "missing " + entry.RowName);
    }
}