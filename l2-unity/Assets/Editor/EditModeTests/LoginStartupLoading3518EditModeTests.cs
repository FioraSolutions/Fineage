using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#3518: login boot uses compact centered startup panel, not fullscreen LoadingWnd overlay.</summary>
public sealed class LoginStartupLoading3518EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string SceneLoaderLifecyclePath =
        "Assets/Scripts/Game/Manager/SceneLoader.Lifecycle.cs";

    [SetUp]
    public void SetUp()
    {
        LoginStartupLoadingOverlay.ResetForEditModeTests();
        WorldTransitionOverlay.ResetForEditModeTests();
    }

    [TearDown]
    public void TearDown()
    {
        LoginStartupLoadingOverlay.ResetForEditModeTests();
        WorldTransitionOverlay.ResetForEditModeTests();
    }

    [Test]
    public void LoadLobbyAndCacheGame_shows_login_startup_overlay_not_world_transition()
    {
        string lifecycle = File.ReadAllText(SceneLoaderLifecyclePath);
        StringAssert.Contains("LoginStartupLoadingOverlay.Show()", lifecycle);
        StringAssert.DoesNotContain("WorldTransitionOverlay.Show()", lifecycle);
    }

    [Test]
    public void Uss_login_startup_panel_is_546_by_425_centered()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        string panelRule = ExtractRuleBlock(uss, ".il-login-startup-loading-panel");
        StringAssert.Contains("width: 546px", panelRule);
        StringAssert.Contains("height: 425px", panelRule);

        string rootRule = ExtractRuleBlock(uss, ".il-login-startup-loading-root");
        StringAssert.Contains("align-items: center", rootRule);
        StringAssert.Contains("justify-content: center", rootRule);
        StringAssert.DoesNotContain("loading02-k", rootRule);
    }

    [Test]
    public void Startup_overlay_uxml_does_not_use_fullscreen_zone_loading_classes()
    {
        VisualTreeAsset overlay =
            Resources.Load<VisualTreeAsset>(LoginStartupLoadingCatalog.OverlayUxmlResource);
        Assert.IsNotNull(overlay, LoginStartupLoadingCatalog.OverlayUxmlResource);
        TemplateContainer tree = overlay.Instantiate();
        VisualElement panel = tree.Q("LoginStartupLoadingPanel");
        Assert.IsNotNull(panel);
        Assert.IsTrue(panel.ClassListContains("il-login-startup-loading-panel"));
        Assert.IsFalse(panel.ClassListContains("il-native-zone-loading-root"));
        Assert.IsNull(panel.Q("BackTex"));
        Assert.IsNotNull(panel.Q("LogoTex"));
    }

    [Test]
    public void Startup_overlay_label_uses_FineageLocalization_key()
    {
        Assert.AreEqual(
            "Loading...",
            FineageLocalization.Get(LoginStartupLoadingOverlay.LoadingOverlayTextKey));
    }

    [Test]
    public void Login_startup_overlay_show_hide_ignores_clicks_when_hidden()
    {
        try
        {
            LoginStartupLoadingOverlay.Show();
            Assert.IsTrue(LoginStartupLoadingOverlay.IsVisible);

            GameObject host = GameObject.Find("FineageLoginStartupLoadingOverlay");
            Assert.IsNotNull(host);
            UIDocument doc = host.GetComponent<UIDocument>();
            Assert.IsNotNull(doc);
            Assert.AreEqual(PickingMode.Ignore, doc.rootVisualElement.pickingMode);

            LoginStartupLoadingOverlay.Hide();
            Assert.IsFalse(LoginStartupLoadingOverlay.IsVisible);
            Assert.AreEqual(DisplayStyle.None, doc.rootVisualElement.Q("LoginStartupLoadingRoot").style.display);
            Assert.AreEqual(PickingMode.Ignore, doc.rootVisualElement.pickingMode);
        }
        finally
        {
            LoginStartupLoadingOverlay.ResetForEditModeTests();
        }
    }

    [Test]
    public void World_transition_still_uses_fullscreen_loading_back()
    {
        VisualTreeAsset overlay = Resources.Load<VisualTreeAsset>(ZoneLoadingCatalog.OverlayUxmlResource);
        Assert.IsNotNull(overlay);
        TemplateContainer tree = overlay.Instantiate();
        VisualElement back = tree.Q("BackTex");
        Assert.IsNotNull(back);
        Assert.IsTrue(back.ClassListContains("il-native-zone-loading-back"));
    }

    static string ExtractRuleBlock(string uss, string selector)
    {
        int idx = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(idx, 0, "missing USS selector " + selector);
        int start = idx + selector.Length + 2;
        int end = uss.IndexOf('}', start);
        Assert.Greater(end, start);
        return uss.Substring(start, end - start);
    }
}