using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#2764: zone/world loading overlay uses Interlude LoadingWnd artwork, not a flat black curtain.</summary>
public sealed class ZoneLoadingScreen2764EditModeTests
{
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    [Test]
    public void Uss_binds_loading_back_to_L2Font_loading02_k_resource()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        string rule = ExtractRuleBlock(uss, ".il-native-zone-loading-back");
        StringAssert.Contains(
            "background-image: resource('Data/UI/Loading/loading02-k')",
            rule,
            "BackTex must reference the retail loading artwork PNG");
        StringAssert.DoesNotContain("background-image: none", rule);
    }

    [Test]
    public void Uss_zone_loading_root_is_not_black_only_curtain()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        StringAssert.Contains(".il-native-zone-loading-back {", uss);
        StringAssert.Contains(".il-native-zone-loading-label {", uss);
        string gameUxml = Path.Combine(
            Application.dataPath,
            "Resources/Data/UI/_Elements/Game/Lineage2_Game.uxml");
        Assert.IsFalse(
            File.ReadAllText(gameUxml).Contains("il-native-lineage2-game-loading"),
            "Game shell loading must use il-native-zone-loading-* classes");
    }

    [Test]
    public void Game_shell_loading_has_backtex_and_label_children()
    {
        VisualTreeAsset gameShell = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Lineage2_Game");
        Assert.IsNotNull(gameShell);
        TemplateContainer tree = gameShell.Instantiate();
        VisualElement loading = tree.Q("Loading");
        Assert.IsNotNull(loading);
        Assert.IsTrue(loading.ClassListContains("il-native-zone-loading-root"));
        Assert.IsNotNull(loading.Q("BackTex"));
        Assert.IsNotNull(loading.Q<Label>("LoadingLabel"));
    }

    [Test]
    public void World_transition_overlay_uxml_matches_loadingwnd_layout()
    {
        VisualTreeAsset overlay = Resources.Load<VisualTreeAsset>(ZoneLoadingCatalog.OverlayUxmlResource);
        Assert.IsNotNull(overlay, ZoneLoadingCatalog.OverlayUxmlResource);
        TemplateContainer tree = overlay.Instantiate();
        VisualElement curtain = tree.Q("WorldTransitionCurtain");
        Assert.IsNotNull(curtain);
        Assert.IsTrue(curtain.ClassListContains("il-native-zone-loading-root"));
        Assert.IsNotNull(curtain.Q("BackTex"));
    }

    [Test]
    public void Loading_back_texture_resource_exists_at_interlude_resolution()
    {
        Texture2D back = Resources.Load<Texture2D>(ZoneLoadingCatalog.BackTextureResource);
        Assert.IsNotNull(
            back,
            "Missing "
            + ZoneLoadingCatalog.BackTextureResource
            + " — export "
            + ZoneLoadingCatalog.OriginalBackTextureName
            + " from retail systextures/L2Font.utx (tools/interlude/ExportNamedTextures.java + place_login_assets.py)");
        Assert.GreaterOrEqual(back.width, ZoneLoadingCatalog.BackTextureUSizePx);
        Assert.GreaterOrEqual(back.height, ZoneLoadingCatalog.BackTextureVSizePx);
    }

    [Test]
    public void World_transition_overlay_show_uses_backtex_not_flat_black_fill()
    {
        WorldTransitionOverlay.ResetForEditModeTests();
        try
        {
            WorldTransitionOverlay.Show();
            Assert.IsTrue(WorldTransitionOverlay.IsVisible);

            GameObject host = GameObject.Find("FineageWorldTransitionOverlay");
            Assert.IsNotNull(host);
            UIDocument doc = host.GetComponent<UIDocument>();
            Assert.IsNotNull(doc);
            VisualElement back = doc.rootVisualElement.Q("BackTex");
            Assert.IsNotNull(back);
            Assert.IsTrue(back.ClassListContains("il-native-zone-loading-back"));
        }
        finally
        {
            WorldTransitionOverlay.ResetForEditModeTests();
        }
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