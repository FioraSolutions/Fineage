using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// DontDestroyOnLoad full-screen cover for char-select → world entry. Survives Menu/Game scene toggles.
/// </summary>
public static class WorldTransitionOverlay
{
    const string RootName = "FineageWorldTransitionOverlay";
    const float UiSortOrder = 32767f;

    static GameObject _root;
    static Camera _camera;
    static UIDocument _uiDocument;

    public static bool IsVisible => _root != null && _root.activeSelf;

    public static void Show()
    {
        Ensure();
        _root.SetActive(true);
        _camera.enabled = true;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = (int)UiSortOrder;
    }

    public static void Hide()
    {
        if (_root == null)
            return;
        _camera.enabled = false;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = 0;
        _root.SetActive(false);
    }

    static void Ensure()
    {
        if (_root != null)
            return;

        _root = new GameObject(RootName);
        Object.DontDestroyOnLoad(_root);

        _camera = _root.AddComponent<Camera>();
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = Color.black;
        _camera.cullingMask = 0;
        _camera.depth = 1000f;
        _camera.useOcclusionCulling = false;

        _uiDocument = _root.AddComponent<UIDocument>();
        _uiDocument.sortingOrder = (int)UiSortOrder;
        VisualElement curtain = new VisualElement { name = "WorldTransitionCurtain" };
        curtain.style.position = Position.Absolute;
        curtain.style.left = 0;
        curtain.style.right = 0;
        curtain.style.top = 0;
        curtain.style.bottom = 0;
        curtain.style.backgroundColor = Color.black;
        curtain.pickingMode = PickingMode.Ignore;
        _uiDocument.rootVisualElement.Add(curtain);

        _root.SetActive(false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        _root = null;
        _camera = null;
        _uiDocument = null;
    }
}