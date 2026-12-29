using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>ZoneTitleWnd</c>: zone name centered horizontally at about one fifth of the screen height,
/// light text over a dark offset copy (<c>textZoneNameBack</c> / <c>textZoneNameFront</c>). Presentation waits
/// until the live <see cref="L2GameUI"/> HUD document exists and <see cref="WorldTransitionOverlay"/> is hidden.
/// Never blocks clicks.
/// </summary>
public sealed class ZoneNameBannerOverlay : MonoBehaviour, IZoneTitleBanner
{
    static readonly Color FrontColor = new Color(0.86f, 0.86f, 0.84f, 1f);
    static readonly Color BackColor = new Color(0f, 0f, 0f, 1f);
    const int FontSize = 26;

    IGameHudUi _hud;
    VisualElement _root;
    Label _front;
    Label _back;
    string _pendingZoneName;
    readonly ZoneTitleFadeState _fade = new ZoneTitleFadeState();

    public ZoneTitleFadeState Fade => _fade;
    public bool IsPresentationActive => _fade.Visible;
    public string ActiveZoneNameForTest => _fade.Visible && _front != null ? _front.text : _pendingZoneName;

    public VisualElement ZoneTitleRootForTest => _root;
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

    void Update() => Tick(Time.unscaledDeltaTime);

    /// <summary>EditMode/PlayMode: advance pending flush and fade without waiting for Unity's player loop.</summary>
    public void Tick(float unscaledDeltaTime)
    {
        TryFlushPending();
        if (_root == null || !_fade.Visible)
            return;

        bool pause = WorldTransitionOverlay.IsVisible;
        float alpha = _fade.Advance(unscaledDeltaTime, pauseClock: pause);
        if (!_fade.Visible)
        {
            _root.style.display = DisplayStyle.None;
            return;
        }

        ApplyAlpha(alpha);
    }

    bool TryFlushPending()
    {
        if (string.IsNullOrEmpty(_pendingZoneName))
            return false;
        if (WorldTransitionOverlay.IsVisible)
            return false;
        if (!EnsureUi())
            return false;

        string name = _pendingZoneName;
        _pendingZoneName = null;
        _front.text = name;
        _back.text = name;
        _fade.Begin();
        _root.style.display = DisplayStyle.Flex;
        ApplyAlpha(0f);
        return true;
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
        _root.style.left = 0;
        _root.style.right = 0;
        _root.style.top = Length.Percent(20);
        _root.style.alignItems = Align.Center;
        _root.pickingMode = PickingMode.Ignore;
        _root.style.display = DisplayStyle.None;
        document.rootVisualElement.Add(_root);

        var holder = new VisualElement { name = "ZoneTitleHolder" };
        holder.pickingMode = PickingMode.Ignore;
        _root.Add(holder);

        _back = MakeLabel("textZoneNameBack", BackColor);
        _back.style.position = Position.Absolute;
        _back.style.left = 2;
        _back.style.top = 2;
        _front = MakeLabel("textZoneNameFront", FrontColor);
        holder.Add(_back);
        holder.Add(_front);
        return true;
    }

    static Label MakeLabel(string name, Color color)
    {
        var l = new Label { name = name };
        l.pickingMode = PickingMode.Ignore;
        l.style.fontSize = FontSize;
        l.style.unityFontStyleAndWeight = FontStyle.Bold;
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        l.style.color = color;
        return l;
    }

    void TearDownVisuals()
    {
        if (_root != null && _root.parent != null)
            _root.RemoveFromHierarchy();
        _root = null;
        _front = null;
        _back = null;
    }

    void ApplyAlpha(float alpha) => _root.style.opacity = alpha;
}