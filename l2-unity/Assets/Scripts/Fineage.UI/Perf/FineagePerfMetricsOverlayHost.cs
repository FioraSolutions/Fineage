using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Top-left perf overlay (UI Toolkit). Ctrl+Alt+F11 toggles visibility via <see cref="FineageClientPerfDriver"/>.</summary>
public sealed class FineagePerfMetricsOverlayHost : MonoBehaviour
{
    UIDocument _document;
    PanelSettings _runtimePanelSettings;
    VisualElement _root;
    Label _label;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (Object.FindAnyObjectByType<FineagePerfMetricsOverlayHost>() != null)
            return;

        var go = new GameObject(nameof(FineagePerfMetricsOverlayHost));
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<FineagePerfMetricsOverlayHost>();
    }

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        hideFlags = HideFlags.HideAndDontSave;
        FineageClientPerfOverlayHostRegistry.Bind(OnSnapshot);
    }

    void OnDestroy()
    {
        FineageClientPerfOverlayHostRegistry.Clear();
        if (_runtimePanelSettings != null)
        {
            Destroy(_runtimePanelSettings);
            _runtimePanelSettings = null;
        }
    }

    void EnsureUi()
    {
        if (_label != null)
            return;

        _document = gameObject.AddComponent<UIDocument>();
        _document.panelSettings = ResolvePanelSettings(_document);
        _document.sortingOrder = 32000;
        if (_document.rootVisualElement == null)
            return;

        _root = new VisualElement { name = "FineagePerfOverlayRoot" };
        _root.style.position = Position.Absolute;
        _root.style.left = 8;
        _root.style.top = 8;
        _root.style.maxWidth = 480;
        _root.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
        _root.style.paddingLeft = 8;
        _root.style.paddingRight = 8;
        _root.style.paddingTop = 6;
        _root.style.paddingBottom = 6;
        _root.pickingMode = PickingMode.Ignore;

        _label = new Label { name = "FineagePerfOverlayText" };
        _label.style.fontSize = 12;
        _label.style.color = new Color(0.95f, 0.95f, 0.95f, 1f);
        _label.style.whiteSpace = WhiteSpace.Normal;
        _label.pickingMode = PickingMode.Ignore;
        _root.Add(_label);

        _document.rootVisualElement.Add(_root);
        _root.style.display = DisplayStyle.None;
    }

    void OnSnapshot(FineageClientPerfSnapshot snapshot)
    {
        FineageClientPerfService service = FineageClientPerfService.Shared;
        if (service == null || !service.OverlayToggle.Visible)
        {
            if (_root != null)
                _root.style.display = DisplayStyle.None;
            return;
        }

        EnsureUi();
        if (_root == null || _label == null)
            return;
        _root.style.display = DisplayStyle.Flex;
        _label.text = FineagePerfMetricsFormatter.FormatOverlayBlock(snapshot);
    }

    PanelSettings ResolvePanelSettings(UIDocument self)
    {
        foreach (UIDocument doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
        {
            if (doc != self && doc.panelSettings != null)
                return doc.panelSettings;
        }

        _runtimePanelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _runtimePanelSettings.hideFlags = HideFlags.HideAndDontSave;
        return _runtimePanelSettings;
    }
}