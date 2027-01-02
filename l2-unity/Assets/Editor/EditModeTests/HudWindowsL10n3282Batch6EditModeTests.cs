using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class HudWindowsL10n3282Batch6EditModeTests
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
    public void Crafting_item_labels_and_title_follow_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>(CraftingItemWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("CraftingItemWnd");
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        CraftingItemWindow.ApplyCraftingItemStaticLabels(root);
        Assert.AreEqual("Materials", root.Q<Label>("labelMaterials")?.text);
        Assert.AreEqual(table.Get(CraftingItemWindowCatalog.SysstringWindowTitle), CraftingItemWindow.ResolveCraftingItemTitle());

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        CraftingItemWindow.ApplyCraftingItemStaticLabels(root);
        Assert.AreEqual("Материалы", root.Q<Label>("labelMaterials")?.text);
    }

    [Test]
    public void Skill_learn_list_and_description_chrome_follow_locale()
    {
        SysStringTable table = BindSysstrings();
        var listUxml = Resources.Load<VisualTreeAsset>(SkillLearnWindowCatalog.UxmlResource);
        var descUxml = Resources.Load<VisualTreeAsset>(DescriptionSkillWindowCatalog.UxmlResource);
        Assert.IsNotNull(listUxml);
        Assert.IsNotNull(descUxml);
        VisualElement list = listUxml.Instantiate().Q("SkillLearnWnd");
        VisualElement desc = descUxml.Instantiate().Q("DescriptionSkillWnd");

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        SkillLearnWindow.ApplySkillLearnListStaticLabels(list);
        DescriptionSkillWindow.ApplyDescriptionSkillStaticLabels(desc);

        Assert.AreEqual("Умения", list.Q<Label>("labelNameWindow")?.text);
        Assert.AreEqual("Описание умения", desc.Q<VisualElement>("Head")?.Q<Label>("labelNameWindow")?.text);
        Assert.AreEqual(table.Get(DescriptionSkillWindowCatalog.SysstringButtonLearn),
            desc.Q<Button>("LearnButton")?.Q<Label>("ButtonLabel")?.text);
    }

    [Test]
    public void Clan_ask_join_body_and_buttons_use_sysmsg_and_sysstrings()
    {
        SysStringTable sysTable = BindSysstrings();
        var systemTable = new SystemMessageTable();
        TablePacketServices.Bind(systemMessages: systemTable);
        sysTable.Initialize();
        systemTable.Initialize();

        const string hero = "Hero";
        const string clan = "Wolves";
        PlayerLanguage.SetTag("en");
        string enBody = ClanAskJoinWindow.FormatInvitationMessage(hero, clan);
        Assert.IsTrue(enBody.Contains(hero));
        Assert.IsTrue(enBody.Contains(clan));

        var uxml = Resources.Load<VisualTreeAsset>(ClanAskJoinWindowCatalog.UxmlResource);
        VisualElement root = uxml.Instantiate().Q("ClanAskJoinWnd");
        ClanAskJoinWindow.ApplyClanAskJoinStaticLabels(root);
        Assert.AreEqual(sysTable.Get(ClanAskJoinWindowCatalog.SysstringButtonYes),
            root.Q<Button>("YesButton")?.Q<Label>("ButtonLabel")?.text);

        PlayerLanguage.SetTag("ru");
        sysTable.Initialize();
        systemTable.Initialize();
        Assert.AreEqual("Приглашение в клан", ClanAskJoinWindow.ResolveClanAskJoinTitle());
    }

    [Test]
    public void Exit_window_static_rows_and_titles_switch_with_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>(ExitWindowCatalog.UxmlResource);
        VisualElement root = uxml.Instantiate().Q("ExitWnd");
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        ExitWindow.ApplyExitWindowStaticLabels(root);
        Assert.AreEqual("Получено опыта", root.Q("FirstRow")?.Q<Label>(className: "il-native-exit-info-row-title")?.text);
        Assert.AreEqual("Перезапуск игры", L10n.Get(ExitWindowCatalog.UiKeyRestartGameTitle));
    }

    [Test]
    public void Chat_tab_headers_switch_with_locale()
    {
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Chat/ChatWindow");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate();

        PlayerLanguage.SetTag("en");
        L10nUiBinder.Bind(root);
        Assert.AreEqual("All", root.Q<Button>("ChatTabCtrl_NormalChat")?.text);

        PlayerLanguage.SetTag("ru");
        L10nUiBinder.Bind(root);
        Assert.AreEqual("Общий", root.Q<Button>("ChatTabCtrl_NormalChat")?.text);
    }

    [Test]
    public void Batch6_ui_keys_have_en_ru_placeholder_parity()
    {
        string enPath = Path.Combine(Application.dataPath, "Resources/Data/Localization/ui-en.json");
        string ruPath = Path.Combine(Application.dataPath, "Resources/Data/Localization/ui-ru.json");
        var english = L10nStringsJson.Parse(File.ReadAllText(enPath));
        var russian = L10nStringsJson.Parse(File.ReadAllText(ruPath));

        string[] keys =
        {
            CraftingItemWindowCatalog.UiKeyMaterials,
            CraftingItemWindowCatalog.UiKeyReceive,
            CraftingItemWindowCatalog.UiKeyBack,
            DescriptionSkillWindowCatalog.UiKeyDescriptionTitle,
            DescriptionSkillWindowCatalog.UiKeyRequiresMp,
            DescriptionSkillWindowCatalog.UiKeyBack,
            ClanAskJoinWindowCatalog.UiKeyTitle,
            ExitWindowCatalog.UiKeyPlayReportTitle,
            ExitWindowCatalog.UiKeyExpAcquired,
            ExitWindowCatalog.UiKeyAdenaAcquired,
            ExitWindowCatalog.UiKeyItemAcquired,
            ExitWindowCatalog.UiKeyExitGameTitle,
            ExitWindowCatalog.UiKeyRestartGameTitle,
        };

        foreach (string key in keys)
        {
            Assert.IsTrue(english.ContainsKey(key), "ui-en missing " + key);
            Assert.IsTrue(russian.ContainsKey(key), "ui-ru missing " + key);
            Assert.IsTrue(
                L10nFormatTokens.PlaceholdersMatch(english[key], russian[key]),
                "placeholder mismatch for " + key);
        }
    }
}