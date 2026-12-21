using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>ZoneTitleWnd</c>: zone name centered horizontally at about one fifth of the screen height,
/// light text over a dark offset copy (<c>textZoneNameBack</c> / <c>textZoneNameFront</c>), shown for 4 s with
/// a soft fade. Never blocks clicks.
/// </summary>
public sealed class ZoneNameBannerOverlay : MonoBehaviour
{
    static readonly Color FrontColor = new Color(0.86f, 0.86f, 0.84f, 1f);
    static readonly Color BackColor = new Color(0f, 0f, 0f, 1f);
    const int FontSize = 26;

    static ZoneNameBannerOverlay _instance;
    UIDocument _document;
    VisualElement _root;
    Label _front;
    Label _back;
    readonly ZoneTitleFadeState _fade = new ZoneTitleFadeState();

    public static ZoneNameBannerOverlay Instance => _instance;
    public ZoneTitleFadeState Fade => _fade;

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }
        _instance = this;
        ZoneTransitionPacketServices.Bind(banner: this);
    }

    void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    bool EnsureUi()
    {
        if (_front != null)
            return true;
        _document = GetComponent<UIDocument>();
        if (_document == null)
            _document = gameObject.AddComponent<UIDocument>();
        if (_document.rootVisualElement == null)
        {
            Debug.LogError("[ZoneTitle] UIDocument on " + gameObject.name + " has no rootVisualElement (PanelSettings missing) — zone title not shown.");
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
        _document.rootVisualElement.Add(_root);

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

    public void Show(string zoneName)
    {
        if (string.IsNullOrEmpty(zoneName))
        {
            Debug.LogError("[ZoneTitle] Show called with empty zone name");
            return;
        }

        if (!EnsureUi())
            return;
        _front.text = zoneName;
        _back.text = zoneName;
        _fade.Begin();
        _root.style.display = DisplayStyle.Flex;
        ApplyAlpha(0f);
    }

    void Update()
    {
        if (_root == null || !_fade.Visible)
            return;
        float alpha = _fade.Advance(Time.unscaledDeltaTime);
        if (!_fade.Visible)
        {
            _root.style.display = DisplayStyle.None;
            return;
        }

        ApplyAlpha(alpha);
    }

    void ApplyAlpha(float alpha) => _root.style.opacity = alpha;
}
