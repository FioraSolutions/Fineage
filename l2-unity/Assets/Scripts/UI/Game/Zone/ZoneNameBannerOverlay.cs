using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>ZoneTitleWnd</c>: <c>texZoneTitleFontDeco</c>, <c>textZoneNameBack</c> / <c>textZoneNameFront</c>,
/// positioned per <c>BeginShowZoneName</c> after measuring text width. Presentation waits until the live
/// <see cref="L2GameUI"/> HUD document exists and <see cref="WorldTransitionOverlay"/> is hidden.
/// Never blocks clicks.
/// </summary>
public sealed class ZoneNameBannerOverlay : MonoBehaviour, IZoneTitleBanner
{
    const string FontDecoResource = "Data/UI/Status/fontdeco";
    const int StartZoneNameX = 100;
    const int StartZoneNameY = 80;
    const int WindowHeight = 200;
    const int FontDecoSize = 256;
    const int FontSize = 26;
    const int ShadowOffset = 3;
    const int TextOffsetY = 4;

    static readonly Color FrontColor = new Color32(0xF0, 0xF0, 0xDC, 0xFF);
    static readonly Color BackColor = new Color32(0x00, 0x00, 0x00, 0xFF);

    IGameHudUi _hud;
    VisualElement _root;
    VisualElement _fontDeco;
    Label _front;
    Label _back;
    string _pendingZoneName;
    bool _presentationCommitted;
    readonly ZoneTitleFadeState _fade = new ZoneTitleFadeState();

    public ZoneTitleFadeState Fade => _fade;
    public bool IsPresentationActive => _fade.Visible;
    public string ActiveZoneNameForTest => _fade.Visible && _front != null ? _front.text : _pendingZoneName;

    public VisualElement ZoneTitleRootForTest => _root;
    public VisualElement TexZoneTitleFontDecoForTest => _fontDeco;
    public Label TextZoneNameFrontForTest => _front;
    public Label TextZoneNameBackForTest => _back;

    public void BindHud(IGameHudUi hud)
    {
        _hud = hud;
        TearDownVisuals();
        _pendingZoneName = null;
        _fade.Hide();
    }

    void OnDestroy() => TearDownVisuals();

    public void QueuePresentation(string zoneName)
    {
        if (string.IsNullOrEmpty(zoneName))
        {
            Debug.LogError("[ZoneTitle] QueuePresentation called with empty zone name");
            return;
        }

        _pendingZoneName = zoneName;
        TryFlushPending();
    }

    public void Pump(float unscaledDeltaTime) => Tick(unscaledDeltaTime);

    public bool ConsumePresentationCommitted()
    {
        if (!_presentationCommitted)
            return false;
        _presentationCommitted = false;
        return true;
    }

    void Update() => Tick(Time.unscaledDeltaTime);

    /// <summary>EditMode/PlayMode: advance pending flush and timer without waiting for Unity's player loop.</summary>
    public void Tick(float unscaledDeltaTime)
    {
        TryFlushPending();
        if (_root == null || !_fade.Visible)
            return;

        bool pause = WorldTransitionOverlay.IsVisible || TeleportFadeOverlay.IsVisible;
        float alpha = _fade.Advance(unscaledDeltaTime, pauseClock: pause);
        if (!_fade.Visible)
        {
            _root.style.display = DisplayStyle.None;
            return;
        }

        _root.style.opacity = alpha;
    }

    bool TryFlushPending()
    {
        if (string.IsNullOrEmpty(_pendingZoneName))
            return false;
        if (WorldTransitionOverlay.IsVisible || TeleportFadeOverlay.IsVisible)
            return false;
        if (!EnsureUi())
            return false;

        string name = _pendingZoneName;
        _pendingZoneName = null;
        PresentZoneName(name);
        return true;
    }

    void PresentZoneName(string zoneName)
    {
        _front.text = zoneName;
        _back.text = zoneName;
        LayoutForZoneName(zoneName);
        _fade.Begin();
        _root.style.display = DisplayStyle.Flex;
        _root.style.opacity = 1f;
        _presentationCommitted = true;
    }

    void LayoutForZoneName(string zoneName)
    {
        VisualElement hudRoot = _root.parent;
        if (hudRoot == null)
            return;

        hudRoot.MarkDirtyRepaint();
        _root.MarkDirtyRepaint();
        ForceLayoutPass(hudRoot);

        float screenWidth = hudRoot.layout.width;
        float screenHeight = hudRoot.layout.height;
        if (screenWidth < 1f || screenHeight < 1f)
        {
            screenWidth = hudRoot.resolvedStyle.width;
            screenHeight = hudRoot.resolvedStyle.height;
        }

        float textWidth = MeasureTextWidth(_front, zoneName);
        int windowWidth = Mathf.CeilToInt(textWidth) + StartZoneNameX;

        float left = screenWidth * 0.5f - textWidth * 0.5f - StartZoneNameX;
        float top = screenHeight * 0.2f - StartZoneNameY;

        _root.style.position = Position.Absolute;
        _root.style.left = left;
        _root.style.top = top;
        _root.style.right = StyleKeyword.Null;
        _root.style.bottom = StyleKeyword.Null;
        _root.style.width = windowWidth;
        _root.style.height = WindowHeight;
        _root.style.alignItems = Align.FlexStart;
    }

    static void ForceLayoutPass(VisualElement element)
    {
        if (element?.panel == null)
            return;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        object panel = element.panel;
        MethodInfo validateLayout = panel.GetType().GetMethod("ValidateLayout", flags);
        validateLayout?.Invoke(panel, null);
    }

    static float MeasureTextWidth(Label label, string text)
    {
        if (label == null || string.IsNullOrEmpty(text))
            return 0f;

        Vector2 size = label.MeasureTextSize(
            text,
            0f,
            VisualElement.MeasureMode.Undefined,
            0f,
            VisualElement.MeasureMode.Undefined);
        return size.x;
    }

    bool EnsureUi()
    {
        if (_front != null)
            return true;
        if (_hud == null || !_hud.TryGetHudDocument(out UIDocument document))
            return false;
        if (document == null || document.rootVisualElement == null)
        {
            if (document != null)
            {
                Debug.LogError(
                    "[ZoneTitle] HUD UIDocument on " + document.gameObject.name
                    + " has no rootVisualElement (PanelSettings missing or document not initialized) — zone title not shown.");
            }

            return false;
        }

        _root = new VisualElement { name = "ZoneTitleWnd" };
        _root.style.position = Position.Absolute;
        _root.pickingMode = PickingMode.Ignore;
        _root.style.display = DisplayStyle.None;
        _root.style.flexDirection = FlexDirection.Column;
        document.rootVisualElement.Add(_root);

        Texture2D deco = Resources.Load<Texture2D>(FontDecoResource);
        if (deco == null)
        {
            Debug.LogError("[ZoneTitle] missing zone title font deco texture Resources/" + FontDecoResource);
            TearDownVisuals();
            return false;
        }

        _fontDeco = new VisualElement { name = "texZoneTitleFontDeco" };
        _fontDeco.pickingMode = PickingMode.Ignore;
        _fontDeco.style.position = Position.Absolute;
        _fontDeco.style.left = 0;
        _fontDeco.style.top = 0;
        _fontDeco.style.width = FontDecoSize;
        _fontDeco.style.height = FontDecoSize;
        _fontDeco.style.backgroundImage = new StyleBackground(deco);
        _fontDeco.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
        _root.Add(_fontDeco);

        _back = MakeLabel("textZoneNameBack", BackColor);
        _back.style.position = Position.Absolute;
        _back.style.left = StartZoneNameX + ShadowOffset;
        _back.style.top = StartZoneNameY + ShadowOffset;
        _back.style.paddingTop = TextOffsetY;

        _front = MakeLabel("textZoneNameFront", FrontColor);
        _front.style.position = Position.Absolute;
        _front.style.left = StartZoneNameX;
        _front.style.top = StartZoneNameY;
        _front.style.paddingTop = TextOffsetY;

        _root.Add(_back);
        _root.Add(_front);
        return true;
    }

    static Label MakeLabel(string name, Color color)
    {
        var l = new Label { name = name };
        l.pickingMode = PickingMode.Ignore;
        l.style.fontSize = FontSize;
        l.style.unityFontStyleAndWeight = FontStyle.Bold;
        l.style.unityTextAlign = TextAnchor.MiddleLeft;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.marginLeft = 0;
        l.style.marginRight = 0;
        l.style.paddingLeft = 0;
        l.style.paddingRight = 0;
        l.style.color = color;
        return l;
    }

    void TearDownVisuals()
    {
        if (_root != null && _root.parent != null)
            _root.RemoveFromHierarchy();
        _root = null;
        _fontDeco = null;
        _front = null;
        _back = null;
    }
}