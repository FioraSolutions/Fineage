using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class HudWindowsL10n3282Batch5EditModeTests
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
    public void Show_list_prompt_and_buttons_follow_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>(ShowListWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("ShowListWnd");
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        ShowListWindow.ApplyShowListStaticLabels(root);
        Assert.AreEqual("Please select the person you want to transfer to.", root.Q<Label>("textLabel")?.text);
        Assert.AreEqual(table.Get(ShowListWindowCatalog.SysstringStart),
            root.Q<Button>("StartButton")?.Q<Label>("ButtonLabel")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        ShowListWindow.ApplyShowListStaticLabels(root);
        Assert.AreEqual("Выберите персонажа, которому вы хотите передать посылку.", root.Q<Label>("textLabel")?.text);
    }

    [Test]
    public void Map_loc_buttons_and_title_follow_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        var host = new VisualElement { name = "MinimapWnd" };
        host.Add(new Button { name = "MyLocButton" });
        host.Add(new Button { name = "PartyLocButton" });
        host.Add(new Button { name = "TargetButton" });
        host.Add(new Button { name = "ExpandButton" });

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        MapWindow.ApplyMapStaticLabels(host);
        Assert.AreEqual(table.Get(MapWindowCatalog.SysstringCurrentLoc), host.Q<Button>("MyLocButton")?.text);
        Assert.AreEqual("Карта", L10n.Get(MapWindowCatalog.UiKeyWindowTitle));
    }

    [Test]
    public void Manor_seed_column_headers_use_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("ru");
        table.Initialize();
        var columns = ManorWindowCatalog.BuildSeedStockColumns();
        Assert.AreEqual(table.Get(ManorWindowCatalog.SysstringSeedName), columns[0].NameColumn);
        Assert.AreEqual("В наличии", columns[1].NameColumn);
    }

    [Test]
    public void Item_tooltip_weapon_chrome_labels_follow_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipWeapon");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate();

        PlayerLanguage.SetTag("en");
        table.Initialize();
        ToolTipWindowInterludeStrings.ApplyTemplateChrome(root);
        Assert.AreEqual(table.Get(142) + " :", root.Q<Label>("PriceName")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        ToolTipWindowInterludeStrings.ApplyTemplateChrome(root);
        Assert.AreEqual(table.Get(142) + " :", root.Q<Label>("PriceName")?.text);
    }

    [Test]
    public void System_message_dropdown_ok_cancel_use_sysstrings()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SystemMessageDropBoxWidow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate();
        root.Q<Label>("labelText").text = "Select a Unit";

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        SystemMessageWindow.ApplySystemMessageStaticLabels(root);
        Assert.AreEqual("Выберите цель", root.Q<Label>("labelText")?.text);
        Assert.AreEqual(table.Get(DealerWindowCatalog.SysstringButtonOk),
            root.Q<Button>("OkButton")?.Q<Label>("ButtonLabel")?.text);
    }

    [Test]
    public void Clan_member_invite_button_uses_invite_sysstring()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Clan/DetailedContent/MemberInfoContent");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate();

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        ClanWindow.ApplyDetailedClanSubtreeStaticLabels(root);
        Assert.AreEqual(table.Get(ClanWindowCatalog.SysstringInvite),
            root.Q<Button>("NotificationButton")?.Q<Label>("ButtonLabel")?.text);
    }

    [Test]
    public void Macro_and_friend_window_titles_resolve_from_sysstrings()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("en");
        table.Initialize();
        Assert.AreEqual(table.Get(655), MacroFriendWindowCatalog.ResolveMacroListTitle());

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        Assert.AreEqual(table.Get(904), MacroFriendWindowCatalog.ResolveFriendsWindowTitle());
    }

    [Test]
    public void Ui_en_and_ui_ru_include_batch5_keys()
    {
        string[] keys =
        {
            MapWindowCatalog.UiKeyWindowTitle,
            ShowListWindowCatalog.UiKeyPrompt,
            ShowListWindowCatalog.UiKeyTitle,
            ManorWindowCatalog.UiKeyInStock,
            SystemMessageWindowCatalog.UiKeySelectUnit,
            ToolTipWindowCatalog.UiKeyCastingTime,
            "ui.sysmenu.macro_unavailable",
        };

        foreach (string key in keys)
        {
            PlayerLanguage.SetTag("en");
            Assert.IsFalse(string.IsNullOrWhiteSpace(FineageLocalization.Get(key)), "ui-en missing " + key);
            PlayerLanguage.SetTag("ru");
            Assert.IsFalse(string.IsNullOrWhiteSpace(FineageLocalization.Get(key)), "ui-ru missing " + key);
        }
    }
}