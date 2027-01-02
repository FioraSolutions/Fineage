using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class HudWindowsL10n3282Batch3EditModeTests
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
    public void Target_pledge_header_captions_use_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q(TargetWindow.TargetWindowLayoutName);
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        TargetWindow.ApplyPledgeStaticLabels(root);
        Assert.AreEqual(table.Get(TargetWindowCatalog.SysstringClanCaption), root.Q<Label>("txtPledge")?.text);
        Assert.AreEqual(table.Get(TargetWindowCatalog.SysstringAllyCaption), root.Q<Label>("txtAlliance")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        TargetWindow.ApplyPledgeStaticLabels(root);
        Assert.AreEqual(table.Get(TargetWindowCatalog.SysstringClanCaption), root.Q<Label>("txtPledge")?.text);
    }

    [Test]
    public void Target_no_clan_and_no_alliance_placeholders_switch_with_locale()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("en");
        table.Initialize();
        Assert.AreEqual(table.Get(TargetWindowCatalog.SysstringNoClan), TargetWindow.ResolveNoClanPlaceholder());
        Assert.AreEqual("No Alliance", TargetWindow.ResolveNoAlliancePlaceholder());

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        Assert.AreEqual(table.Get(TargetWindowCatalog.SysstringNoClan), TargetWindow.ResolveNoClanPlaceholder());
        Assert.AreEqual("Нет альянса", TargetWindow.ResolveNoAlliancePlaceholder());
    }

    [Test]
    public void Status_gauge_readout_titles_switch_with_ui_catalog()
    {
        BindSysstrings();
        PlayerLanguage.SetTag("en");
        Assert.AreEqual("CP 100/200", StatusWindowResourceReadoutForTest("CPBar", 100, 200));

        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("CP 100/200", StatusWindowResourceReadoutForTest("CPBar", 100, 200));
        Assert.AreEqual("HP 50/80", StatusWindowResourceReadoutForTest("HPBar", 50, 80));
    }

    [Test]
    public void Chat_tab_buttons_rebind_on_language_switch()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Chat/ChatWindow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("ChatWnd");
        Assert.IsNotNull(root);
        L10nUiBinder.Bind(root);

        PlayerLanguage.SetTag("en");
        Assert.AreEqual("All", root.Q<Button>("ChatTabCtrl_NormalChat")?.text);

        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Общий", root.Q<Button>("ChatTabCtrl_NormalChat")?.text);
    }

    [Test]
    public void Server_select_chrome_rebinds_on_language_switch()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/ServerSelectWindow");
        Assert.IsNotNull(uxml);
        VisualElement shell = uxml.Instantiate().Q("NCLoginServerWnd");
        Assert.IsNotNull(shell);

        PlayerLanguage.SetTag("en");
        ServerSelectUiBinder.ApplyChromeLabels(shell);
        Assert.AreEqual("Choose Server", shell.Q<Label>("ListTitle")?.text);

        PlayerLanguage.SetTag("ru");
        ServerSelectUiBinder.ApplyChromeLabels(shell);
        Assert.AreEqual("Выбор сервера", shell.Q<Label>("ListTitle")?.text);
    }

    [Test]
    public void Ui_en_and_ui_ru_include_status_and_target_keys()
    {
        PlayerLanguage.SetTag("en");
        Assert.AreEqual("No Alliance", FineageLocalization.Get("ui.target.no_alliance"));
        Assert.AreEqual("CP", FineageLocalization.Get("ui.status.gauge.cp"));

        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Нет альянса", FineageLocalization.Get("ui.target.no_alliance"));
    }

    static string StatusWindowResourceReadoutForTest(string controlName, int current, int max)
    {
        string title = StatusWindow.ResolveGaugeTitle(controlName);
        string numbers = current + "/" + max;
        return string.IsNullOrEmpty(title) ? numbers : title + " " + numbers;
    }
}