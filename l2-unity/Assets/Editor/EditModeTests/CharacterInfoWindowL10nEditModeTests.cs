using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class CharacterInfoWindowL10nEditModeTests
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

    static VisualElement LoadDetailStatusPanel()
    {
        var uxml = Resources.Load<VisualTreeAsset>(CharacterInfoWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        VisualElement detail = uxml.Instantiate().Q("DetailStatusWnd");
        Assert.IsNotNull(detail);
        return detail;
    }

    [Test]
    public void Detail_status_headers_use_sysstring_table_in_english()
    {
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);
        PlayerLanguage.SetTag("en");
        table.Initialize();

        VisualElement detail = LoadDetailStatusPanel();
        CharacterInfoWindow.ApplyDetailStatusStaticLabels(detail);

        Assert.AreEqual(table.Get(93), detail.Q<Label>("CombatName")?.text);
        Assert.AreEqual(table.Get(314), detail.Q<Label>("Clan")?.text);
        Assert.AreEqual("Fame", detail.Q<Label>("txtHeadSociality")?.text);
    }

    [Test]
    public void Detail_status_ui_columns_switch_with_locale()
    {
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        VisualElement detail = LoadDetailStatusPanel();
        CharacterInfoWindow.ApplyDetailStatusStaticLabels(detail);

        Assert.AreEqual("Слава", detail.Q<Label>("txtHeadSociality")?.text);
        Assert.AreEqual("Рек.", detail.Q<Label>("txtHeadRemainSulffrage")?.text);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        CharacterInfoWindow.ApplyDetailStatusStaticLabels(detail);
        Assert.AreEqual("Fame", detail.Q<Label>("txtHeadSociality")?.text);
        Assert.AreEqual("Rec.", detail.Q<Label>("txtHeadRemainSulffrage")?.text);
    }

    [Test]
    public void Sysstring_headers_match_active_sysstring_table()
    {
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);
        PlayerLanguage.SetTag("ru");
        table.Initialize();

        VisualElement detail = LoadDetailStatusPanel();
        CharacterInfoWindow.ApplyDetailStatusStaticLabels(detail);

        Assert.AreEqual(table.Get(93), detail.Q<Label>("CombatName")?.text);
        Assert.AreEqual(table.Get(101), detail.Q<Label>("txtHeadCriminalRate")?.text);
    }
}