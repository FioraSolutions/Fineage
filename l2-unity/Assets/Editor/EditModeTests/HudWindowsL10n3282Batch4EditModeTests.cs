using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class HudWindowsL10n3282Batch4EditModeTests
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
        WorldTransitionOverlay.ResetForEditModeTests();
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
    public void MultiSell_panel_labels_and_buttons_follow_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>(MultiSellWindowCatalog.UxmlResource);
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate().Q("MultiSellWnd");
        Assert.IsNotNull(root);

        PlayerLanguage.SetTag("en");
        table.Initialize();
        MultiSellWindow.ApplyInterludeStaticLabels(root);
        Assert.AreEqual(table.Get(MultiSellWindowCatalog.SysstringPanelItem), root.Q<Label>("labelItem")?.text);
        Assert.AreEqual("Necessary", root.Q<Label>("labelNecessary")?.text);
        Assert.AreEqual(table.Get(MultiSellWindowCatalog.SysstringButtonExchange),
            root.Q<Button>("ExchangeButton")?.Q<Label>("ButtonLabel")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        MultiSellWindow.ApplyInterludeStaticLabels(root);
        Assert.AreEqual("Необходимые", root.Q<Label>("labelNecessary")?.text);
    }

    [Test]
    public void QuantityInput_calculator_buttons_follow_sysstring_locale()
    {
        SysStringTable table = BindSysstrings();
        var uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Calculator/QuantityInput");
        Assert.IsNotNull(uxml);
        VisualElement root = uxml.Instantiate();

        PlayerLanguage.SetTag("en");
        table.Initialize();
        QuantityInput.ApplyCalculatorStaticLabels(root);
        Assert.AreEqual(table.Get(QuantityInput.SysstringButtonOk),
            root.Q<Button>("SuccessButton")?.Q<Label>("ButtonLabel")?.text);
        Assert.AreEqual(table.Get(QuantityInput.SysstringButtonAll),
            root.Q<Button>("ButtonALL")?.Q<Label>("ButtonLabel")?.text);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        QuantityInput.ApplyCalculatorStaticLabels(root);
        Assert.AreEqual(table.Get(QuantityInput.SysstringButtonOk),
            root.Q<Button>("SuccessButton")?.Q<Label>("ButtonLabel")?.text);
    }

    [Test]
    public void Recipe_book_title_uses_sysstring_649_per_locale()
    {
        SysStringTable table = BindSysstrings();
        PlayerLanguage.SetTag("en");
        table.Initialize();
        Assert.AreEqual(table.Get(RecipeBookWindow.SysstringRecipeBookTitle), RecipeBookWindow.ResolveRecipeBookTitle());

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        Assert.AreEqual(table.Get(RecipeBookWindow.SysstringRecipeBookTitle), RecipeBookWindow.ResolveRecipeBookTitle());
    }

    [Test]
    public void Community_board_and_loading_overlay_ui_keys_switch_with_locale()
    {
        PlayerLanguage.SetTag("en");
        Assert.AreEqual("Community Board", HtmlWindow.ResolveCommunityBoardTitle());
        Assert.AreEqual("Loading...", FineageLocalization.Get(WorldTransitionOverlay.LoadingOverlayTextKey));
        Assert.AreEqual("Loading characters…", FineageLocalization.Get(LobbyCharSelectEntryPresentation.LoadingCharactersKey));

        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Доска объявлений", HtmlWindow.ResolveCommunityBoardTitle());
        Assert.AreEqual("Загрузка...", FineageLocalization.Get(WorldTransitionOverlay.LoadingOverlayTextKey));
        Assert.AreEqual("Загрузка персонажей…", FineageLocalization.Get(LobbyCharSelectEntryPresentation.LoadingCharactersKey));
    }

    [Test]
    public void Ui_en_and_ui_ru_include_batch4_keys()
    {
        string[] keys =
        {
            MultiSellWindowCatalog.PanelNecessaryKey,
            HtmlWindowCatalog.CommunityBoardTitleKey,
            HtmlWindowCatalog.ManufactureBrowseTitleKey,
            WorldTransitionOverlay.LoadingOverlayTextKey,
            LobbyCharSelectEntryPresentation.LoadingCharactersKey,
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