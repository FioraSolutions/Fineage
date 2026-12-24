using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// DontDestroyOnLoad full-screen cover for char-select → world entry. Survives Menu/Game scene toggles.
/// </summary>
public static class WorldTransitionOverlay
{
    const string RootName = "FineageWorldTransitionOverlay";
    const string PanelSettingsResourcePath = "Data/UI/_Elements/Lineage2";
    const float UiSortOrder = 32767f;

    static GameObject _root;
    static Camera _camera;
    static UIDocument _uiDocument;
    static VisualElement _curtain;

    public static bool IsVisible =>
        _root != null
        && _root.activeSelf
        && _curtain != null
        && _curtain.style.display == DisplayStyle.Flex;

    public static void Show()
    {
        Ensure();
        _root.SetActive(true);
        _camera.enabled = true;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = (int)UiSortOrder;
        if (_curtain != null)
            _curtain.style.display = DisplayStyle.Flex;
    }

    public static void Hide()
    {
        if (_root == null)
            return;
        _camera.enabled = false;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = 0;
        if (_curtain != null)
            _curtain.style.display = DisplayStyle.None;
    }

    static void Ensure()
    {
        if (_root != null)
            return;

        _root = new GameObject(RootName);
        Object.DontDestroyOnLoad(_root);
        _root.SetActive(true);

        _camera = _root.AddComponent<Camera>();
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Color.black;
        _camera.cullingMask = 0;
        _camera.depth = 1000f;
        _camera.useOcclusionCulling = false;

        _uiDocument = _root.AddComponent<UIDocument>();
        PanelSettings panelSettings = Resources.Load<PanelSettings>(PanelSettingsResourcePath);
        if (panelSettings == null)
        {
            Debug.LogError(
                "[WorldTransitionOverlay] PanelSettings missing at Resources/"
                + PanelSettingsResourcePath);
        }
        else
        {
            _uiDocument.panelSettings = panelSettings;
        }

        _uiDocument.sortingOrder = (int)UiSortOrder;
        _curtain = new VisualElement { name = "WorldTransitionCurtain" };
        _curtain.style.position = Position.Absolute;
        _curtain.style.left = 0;
        _curtain.style.right = 0;
        _curtain.style.top = 0;
        _curtain.style.bottom = 0;
        _curtain.style.backgroundColor = Color.black;
        _curtain.pickingMode = PickingMode.Ignore;
        _curtain.style.display = DisplayStyle.None;
        _uiDocument.rootVisualElement.Add(_curtain);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        _root = null;
        _camera = null;
        _uiDocument = null;
        _curtain = null;
    }
}