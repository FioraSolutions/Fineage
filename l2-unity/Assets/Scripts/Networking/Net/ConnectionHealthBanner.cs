using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// UI Toolkit banner for zone link health (#2898). Lives on a DontDestroyOnLoad host, so
/// "Disconnected from server" survives the scene change back to Login and is not touched by login UI init.
/// </summary>
public sealed class ConnectionHealthBanner : MonoBehaviour
{
    UIDocument _document;
    PanelSettings _runtimePanelSettings;
    VisualElement _banner;
    Label _label;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (FindAnyObjectByType<ConnectionHealthBanner>() != null)
            return;
        var go = new GameObject(nameof(ConnectionHealthBanner));
        go.AddComponent<ConnectionHealthBanner>();
    }

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }

    void OnEnable()
    {
        ConnectionHealth.BannerChanged += Apply;
    }

    void OnDisable()
    {
        ConnectionHealth.BannerChanged -= Apply;
    }

    void OnDestroy()
    {
        if (_runtimePanelSettings != null)
            Destroy(_runtimePanelSettings);
    }

    void Update()
    {
        EnsureUi();
        Apply();
    }

    void EnsureUi()
    {
        if (_label != null || _document != null && _document.rootVisualElement == null)
            return;
        if (_document == null)
        {
            _document = gameObject.AddComponent<UIDocument>();
            _document.panelSettings = ResolvePanelSettings();
            _document.sortingOrder = 32100;
        }
        if (_document.rootVisualElement == null)
            return;

        _banner = new VisualElement { name = "ConnectionHealthBanner" };
        _banner.style.position = Position.Absolute;
        _banner.style.top = 24;
        _banner.style.left = Length.Percent(50);
        _banner.style.translate = new Translate(Length.Percent(-50), 0);
        _banner.style.paddingLeft = 18;
        _banner.style.paddingRight = 18;
        _banner.style.paddingTop = 8;
        _banner.style.paddingBottom = 8;
        _banner.style.backgroundColor = new Color(0.05f, 0.03f, 0.02f, 0.85f);
        _banner.style.borderTopLeftRadius = 4;
        _banner.style.borderTopRightRadius = 4;
        _banner.style.borderBottomLeftRadius = 4;
        _banner.style.borderBottomRightRadius = 4;
        _banner.pickingMode = PickingMode.Ignore;

        _label = new Label { name = "ConnectionHealthBannerText" };
        _label.style.fontSize = 16;
        _label.style.color = new Color(1f, 0.85f, 0.45f, 1f);
        _label.style.unityTextAlign = TextAnchor.MiddleCenter;
        _label.pickingMode = PickingMode.Ignore;
        _banner.Add(_label);
        _document.rootVisualElement.Add(_banner);
        _banner.style.display = DisplayStyle.None;
    }

    void Apply()
    {
        if (_banner == null || _label == null)
            return;
        string text = ConnectionHealth.BannerText;
        bool visible = !string.IsNullOrEmpty(text);
        _banner.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (visible && _label.text != text)
            _label.text = text;
        _label.style.color = text == ConnectionHealth.DisconnectedText
            ? new Color(1f, 0.45f, 0.4f, 1f)
            : new Color(1f, 0.85f, 0.45f, 1f);
    }

    PanelSettings ResolvePanelSettings()
    {
        foreach (UIDocument doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
        {
            if (doc != _document && doc.panelSettings != null)
                return doc.panelSettings;
        }
        _runtimePanelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _runtimePanelSettings.hideFlags = HideFlags.HideAndDontSave;
        return _runtimePanelSettings;
    }
}
