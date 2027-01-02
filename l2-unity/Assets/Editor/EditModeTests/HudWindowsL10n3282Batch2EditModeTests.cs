using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class HudWindowsL10n3282Batch2EditModeTests
{
    const string PrefKey = "opt.locale";

    string _savedLocale;

    [SetUp]
    public void SetUp()
    {
        _savedLocale = PlayerPrefs.GetString(PrefKey, PlayerLocale.Default);
        PlayerPrefs.DeleteKey(PrefKey);
        PlayerLanguage.LoadSavedForRuntime();
        ResetCatalogs();
        FineageLocalization.EnsureLoaded();
    }

    [TearDown]
    public void TearDown()
    {
        PlayerPrefs.SetString(PrefKey, _savedLocale);
        PlayerPrefs.Save();
        PlayerLanguage.LoadSavedForRuntime();
        ResetCatalogs();
    }

    static void ResetCatalogs()
    {
        typeof(FineageLocalization)
            .GetField("_uiCatalog", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, null);
        typeof(FineageLocalization)
            .GetField("_gameCatalog", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, null);
        typeof(L10n)
            .GetField("_catalog", BindingFlags.Static | BindingFlags.NonPublic)
            ?.SetValue(null, null);
    }

    static SysStringTable BindSysstrings()
    {
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);
        table.Initialize();
        return table;
    }

    [Test]
    public void Master_clan_footer_buttons_follow_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>(ClanWindowCatalog.UxmlMasterClanResource);
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("MasterClanWnd");
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        ClanWindow.ApplyMasterClanStaticLabels(root);
        Assert.AreEqual(table.Get(ClanWindowCatalog.SysstringMemberInfo), root.Q<Label>("MemberInfoLabel")?.text);
        Assert.AreEqual("Notice", root.Q<Label>("NoticeLabel")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        ClanWindow.ApplyMasterClanStaticLabels(root);
        Assert.AreEqual(table.Get(ClanWindowCatalog.SysstringMemberInfo), root.Q<Label>("MemberInfoLabel")?.text);
        Assert.AreEqual("Объявление", root.Q<Label>("NoticeLabel")?.text);
    }

    [Test]
    public void Skill_list_tab_headers_use_active_passive_sysstrings()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("ru");
        table.Initialize();

        Assert.AreEqual(table.Get(SkillListWindowCatalog.SysstringTabActive), SkillListWindow.ResolveTabHeaderText("Active"));
        Assert.AreEqual(table.Get(SkillListWindowCatalog.SysstringTabPassive), SkillListWindow.ResolveTabHeaderText("Passive"));

        PlayerLanguage.SetTag("en");
        table.Initialize();
        Assert.AreEqual(table.Get(311), SkillListWindow.ResolveTabHeaderText("Active"));
    }

    [Test]
    public void Menu_tooltips_switch_with_ui_catalog()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/MenuWindow");
        Assert.IsNotNull(uxml);
        VisualElement menu = uxml.Instantiate().Q("MenuWindow");
        Assert.IsNotNull(menu);

        PlayerLanguage.SetTag("en");
        MenuWindow.WireButtonTooltips(menu);
        Assert.AreEqual("Inventory (Alt+V)", menu.Q<Button>("InventoryButton").tooltip);

        PlayerLanguage.SetTag("ru");
        MenuWindow.WireButtonTooltips(menu);
        Assert.AreEqual("Инвентарь (Alt+V)", menu.Q<Button>("InventoryButton").tooltip);
    }

    [Test]
    public void Party_option_sysstring_labels_resolve()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("en");
        table.Initialize();

        Assert.AreEqual(table.Get(PartyMemberListWindowCatalog.SysstringSmallPartyWindow), table.Get(1488));
        Assert.AreEqual(table.Get(PartyMemberListWindowCatalog.SysstringPartyWindowOptions), table.Get(1487));
    }

    [Test]
    public void Ui_en_and_ui_ru_include_clan_and_menu_keys()
    {
        PlayerLanguage.SetTag("en");
        Assert.AreEqual("Join", FineageLocalization.Get("ui.clan.join"));
        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Вступить", FineageLocalization.Get("ui.clan.join"));
        Assert.AreEqual("Карта (Alt+M)", FineageLocalization.Get("ui.menu.tooltip.map"));
    }
}