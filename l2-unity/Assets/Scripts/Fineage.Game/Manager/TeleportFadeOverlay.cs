using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// DontDestroyOnLoad full-screen black curtain for in-world <c>TeleportToLocation</c> (#3539).
/// No LoadingWnd artwork — opacity-only fade out / hold / fade in.
/// </summary>
public static class TeleportFadeOverlay
{
    const string RootName = "FineageTeleportFadeOverlay";
    const string PanelSettingsResourcePath = "Data/UI/_Elements/Lineage2";
    const float UiSortOrder = 32765f;

    static GameObject _root;
    static Camera _camera;
    static UIDocument _uiDocument;
    static VisualElement _curtain;

    public static bool IsVisible =>
        _root != null
        && _root.activeSelf
        && _curtain != null
        && _curtain.style.display == DisplayStyle.Flex;

    /// <summary>0 hides; otherwise shows a solid black overlay at the given opacity.</summary>
    public static void SetOpacity(float opacity)
    {
        if (opacity <= 0.001f)
        {
            Hide();
            return;
        }

        Ensure();
        _root.SetActive(true);
        if (_camera != null)
            _camera.enabled = true;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = (int)UiSortOrder;

        _curtain.style.display = DisplayStyle.Flex;
        float a = opacity < 0f ? 0f : opacity > 1f ? 1f : opacity;
        _curtain.style.opacity = a;
    }

    public static void Hide()
    {
        if (_root == null)
            return;
        if (_camera != null)
            _camera.enabled = false;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = 0;
        if (_curtain != null)
        {
            _curtain.style.display = DisplayStyle.None;
            _curtain.style.opacity = 0f;
        }
    }

    /// <summary>EditMode tests: tear down overlay instances between fixtures.</summary>
    public static void ResetForEditModeTests()
    {
        Hide();
        if (_root != null)
            Object.DestroyImmediate(_root);
        _root = null;
        _camera = null;
        _uiDocument = null;
        _curtain = null;
    }

    static void Ensure()
    {
        if (_root != null)
            return;

        GameObject root = new GameObject(RootName);
        try
        {
            if (Application.isPlaying)
                Object.DontDestroyOnLoad(root);
            root.SetActive(true);

            Camera camera = root.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            camera.depth = 999.5f;
            camera.useOcclusionCulling = false;

            UIDocument uiDocument = root.AddComponent<UIDocument>();
            PanelSettings panelSettings = Resources.Load<PanelSettings>(PanelSettingsResourcePath);
            if (panelSettings == null)
            {
                Debug.LogError(
                    "[TeleportFadeOverlay] PanelSettings missing at Resources/"
                    + PanelSettingsResourcePath);
            }
            else
            {
                uiDocument.panelSettings = panelSettings;
            }

            uiDocument.sortingOrder = (int)UiSortOrder;
            uiDocument.rootVisualElement.pickingMode = PickingMode.Ignore;

            var curtain = new VisualElement { name = "TeleportFadeCurtain", pickingMode = PickingMode.Ignore };
            curtain.style.position = Position.Absolute;
            curtain.style.left = 0f;
            curtain.style.right = 0f;
            curtain.style.top = 0f;
            curtain.style.bottom = 0f;
            curtain.style.width = Length.Percent(100f);
            curtain.style.height = Length.Percent(100f);
            curtain.style.backgroundColor = Color.black;
            curtain.style.display = DisplayStyle.None;
            curtain.style.opacity = 0f;

            uiDocument.rootVisualElement.Add(curtain);

            _root = root;
            _camera = camera;
            _uiDocument = uiDocument;
            _curtain = curtain;
        }
        catch
        {
            if (root != null)
                Object.DestroyImmediate(root);
            _root = null;
            _camera = null;
            _uiDocument = null;
            _curtain = null;
            throw;
        }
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