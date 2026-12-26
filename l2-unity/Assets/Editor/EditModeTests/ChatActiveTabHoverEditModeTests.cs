using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>#2895 — the selected chat tab must keep the active art on hover.</summary>
public sealed class ChatActiveTabHoverEditModeTests
{
    const string StyleSheet = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";
    const string ChatUxml = "Assets/Resources/Data/UI/_Elements/Game/Chat/ChatWindow.uxml";

    GameObject _panelHost;
    UIDocument _document;
    PanelSettings _panelSettings;

    [SetUp]
    public void SetUpPanel()
    {
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _panelSettings.hideFlags = HideFlags.HideAndDontSave;
        _panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
            "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        if (theme != null)
            _panelSettings.themeStyleSheet = theme;
        _panelHost = new GameObject("ChatActiveTabHoverPanel");
        _panelHost.hideFlags = HideFlags.HideAndDontSave;
        _document = _panelHost.AddComponent<UIDocument>();
        _document.panelSettings = _panelSettings;
    }

    [TearDown]
    public void TearDownPanel()
    {
        if (_panelHost != null)
            UnityEngine.Object.DestroyImmediate(_panelHost);
        if (_panelSettings != null)
            UnityEngine.Object.DestroyImmediate(_panelSettings);
    }

    [Test]
    public void Active_chat_tab_hover_does_not_swap_to_inactive_hover_texture()
    {
        string uss = File.ReadAllText(StyleSheet);
        StringAssert.DoesNotContain(".chat-window .tab-header.active:hover", uss,
            "active chat tabs must not share the inactive hover (chatting_tab2_over) rule");

        int hoverBlock = uss.IndexOf(".chat-window .unity-tab__header:checked:hover", System.StringComparison.Ordinal);
        Assert.Greater(hoverBlock, 0, "chat hover rule block missing");
        string snippet = uss.Substring(hoverBlock, 240);
        StringAssert.Contains("chatting_tab2_over", snippet);
        StringAssert.DoesNotContain("tab-header.active", snippet);
    }

    [Test]
    public void Native_chat_active_tab_hover_keeps_selected_texture_and_text_color()
    {
        string uss = File.ReadAllText(StyleSheet);
        string block = ReadUssRuleBlock(uss, ".il-native-chat-tabctrl > .tab-header.active:hover");
        StringAssert.Contains("chatting_tab1", block);
        StringAssert.DoesNotContain("chatting_tab2_over", block);
        StringAssert.Contains("color: rgb(214, 204, 160)", block);
    }

    [Test]
    public void Active_chat_tab_keeps_selected_background_class()
    {
        string uss = File.ReadAllText(StyleSheet);
        int active = uss.IndexOf(".chat-window .tab-header.active {", System.StringComparison.Ordinal);
        Assert.Greater(active, 0);
        string block = uss.Substring(active, uss.IndexOf('}', active) - active);
        StringAssert.Contains("chatting_tab1", block);
    }

    [UnityTest]
    public IEnumerator Hovered_active_native_chat_tab_resolves_selected_background()
    {
        VisualElement root = _document.rootVisualElement;
        Assert.IsNotNull(root);
        root.style.width = 1024;
        root.style.height = 768;

        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ChatUxml);
        Assert.IsNotNull(asset);
        TemplateContainer tree = asset.Instantiate();
        root.Add(tree);
        VisualElement chat = tree.Q("ChatWnd");
        Assert.IsNotNull(chat);

        Button tab = chat.Q<Button>("ChatTabCtrl_NormalChat");
        Assert.IsNotNull(tab);
        tab.AddToClassList("active");
        SetPseudoHover(tab);

        for (int i = 0; i < 12; i++)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }

        Assert.IsTrue(tab.resolvedStyle.backgroundImage.texture != null
                      || tab.resolvedStyle.backgroundImage.sprite != null,
            "active hovered tab should resolve a background image");

        Texture inactiveHover = LoadChatTexture("chatting_tab2_over");
        Texture selected = LoadChatTexture("chatting_tab1");
        Texture resolved = tab.resolvedStyle.backgroundImage.texture;
        if (resolved == null && tab.resolvedStyle.backgroundImage.sprite != null)
            resolved = tab.resolvedStyle.backgroundImage.sprite.texture;

        Assert.IsNotNull(resolved);
        Assert.AreEqual(selected, resolved, "active tab hover must keep chatting_tab1, not inactive hover art");
        Assert.AreNotEqual(inactiveHover, resolved);
        Color expectedText = new Color(214f / 255f, 204f / 255f, 160f / 255f, 1f);
        Color actualText = tab.resolvedStyle.color;
        Assert.AreEqual(expectedText.r, actualText.r, 0.02f);
        Assert.AreEqual(expectedText.g, actualText.g, 0.02f);
        Assert.AreEqual(expectedText.b, actualText.b, 0.02f);
        Assert.AreEqual(expectedText.a, actualText.a, 0.02f);
    }

    static void SetPseudoHover(VisualElement element)
    {
        Type pseudoStatesType = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.PseudoStates")
            ?? throw new InvalidOperationException("PseudoStates type missing from UnityEngine.UIElements");
        PropertyInfo pseudoStatesProp = typeof(VisualElement).GetProperty(
            "pseudoStates",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(pseudoStatesProp, "VisualElement.pseudoStates property missing");
        object current = pseudoStatesProp.GetValue(element);
        object hover = Enum.Parse(pseudoStatesType, "Hover");
        int combined = Convert.ToInt32(current) | Convert.ToInt32(hover);
        pseudoStatesProp.SetValue(element, Enum.ToObject(pseudoStatesType, combined));
    }

    static Texture LoadChatTexture(string stem)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Data/UI/Chat/" + stem + ".png");
    }

    static string ReadUssRuleBlock(string uss, string selector)
    {
        string needle = selector + " {";
        int start = uss.IndexOf(needle, System.StringComparison.Ordinal);
        Assert.Greater(start, 0, "missing USS rule " + selector);
        int open = uss.IndexOf('{', start);
        int close = uss.IndexOf('}', open);
        Assert.Greater(close, open);
        return uss.Substring(open, close - open + 1);
    }
}