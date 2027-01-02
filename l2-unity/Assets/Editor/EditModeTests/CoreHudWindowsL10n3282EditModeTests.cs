using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class CoreHudWindowsL10n3282EditModeTests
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
    public void Action_window_category_titles_follow_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>(ActionWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("ActionWnd");
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        ActionWindow.ApplyCategoryStaticLabels(root);
        Assert.AreEqual(table.Get(103), root.Q<Label>("BasicTitle")?.text);
        Assert.AreEqual(table.Get(130), root.Q<Label>("PartyTitle")?.text);
        Assert.AreEqual(table.Get(100), root.Q<Label>("SocialTitle")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        ActionWindow.ApplyCategoryStaticLabels(root);
        Assert.AreEqual(table.Get(103), root.Q<Label>("BasicTitle")?.text);
        Assert.AreEqual(table.Get(130), root.Q<Label>("PartyTitle")?.text);
    }

    [Test]
    public void Trade_exchange_list_header_uses_sysstring_1435()
    {
        SysStringTable table = BindSysstrings();
        var host = new VisualElement { name = "TradeWnd" };
        var label = new Label { name = TradeWindowCatalog.TradeNameTextConstControl };
        host.Add(label);
        Label cached = null;

        PlayerLanguage.SetTag("en");
        table.Initialize();
        TradeWindow.ApplyExchangeListHeader(host, ref cached);
        Assert.AreEqual(table.Get(TradeWindowCatalog.SysstringMyExchangeList), label.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        TradeWindow.ApplyExchangeListHeader(host, ref cached);
        Assert.AreEqual(table.Get(TradeWindowCatalog.SysstringMyExchangeList), label.text);
    }

    [Test]
    public void Enchant_choose_target_prompt_uses_sysstring_1221()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("en");
        table.Initialize();
        Assert.IsTrue(EnchantWindow.TryGetSysstring(ItemEnchantSessionState.SysStringChooseTarget, out string en));
        Assert.AreEqual(table.Get(1221), en);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        Assert.IsTrue(EnchantWindow.TryGetSysstring(ItemEnchantSessionState.SysStringChooseTarget, out string ru));
        Assert.AreEqual(table.Get(1221), ru);
    }

    [Test]
    public void Inventory_tab_labels_use_interlude_sysstring_ids()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("ru");
        table.Initialize();

        string itemTab = InventoryWindow.ResolveTabHeaderText("Items");
        string questTab = InventoryWindow.ResolveTabHeaderText("Quest");
        Assert.AreEqual(table.Get(InventoryWindowCatalog.SysstringTabItem), itemTab);
        Assert.AreEqual(table.Get(InventoryWindowCatalog.SysstringTabQuest), questTab);
    }

    [Test]
    public void Inventory_trash_tooltip_switches_with_ui_locale()
    {
        BindSysstrings();
        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Удалить", L10n.Get(InventoryWindowCatalog.UiKeyTrashTooltip));

        PlayerLanguage.SetTag("en");
        Assert.AreEqual("Trash", L10n.Get(InventoryWindowCatalog.UiKeyTrashTooltip));
    }

    [Test]
    public void Party_and_trade_dialog_format_strings_reload_with_system_message_table()
    {
        var sysTable = new SystemMessageTable();
        TablePacketServices.Bind(systemMessages: sysTable);
        sysTable.Initialize();

        const string requester = "Hero";
        string tradeEn = InterludeSystemMsgFormat.Format(100, requester);
        Assert.IsFalse(string.IsNullOrEmpty(tradeEn));
        Assert.IsTrue(tradeEn.Contains(requester));

        PlayerLanguage.SetTag("ru");
        sysTable.Initialize();
        string tradeRu = InterludeSystemMsgFormat.Format(100, requester);
        Assert.IsFalse(string.IsNullOrEmpty(tradeRu));
        Assert.IsTrue(tradeRu.Contains(requester));
    }
}