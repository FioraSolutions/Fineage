using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// DontDestroyOnLoad full-screen cover for char-select → world entry. Survives Menu/Game scene toggles.
/// Uses Interlude <c>LoadingWnd.BackTex</c> artwork (#2764). In-world teleports use <see cref="TeleportFadeOverlay"/>.
/// </summary>
public static class WorldTransitionOverlay
{
    const string RootName = "FineageWorldTransitionOverlay";
    const string PanelSettingsResourcePath = "Data/UI/_Elements/Lineage2";
    const float UiSortOrder = 32767f;

    static GameObject _root;
    static Camera _camera;
    static UIDocument _uiDocument;
    static VisualElement _tree;
    static VisualElement _curtain;
    static Label _loadingLabel;
    static bool _loadingLocaleHookInstalled;

    public static bool IsVisible =>
        _root != null
        && _root.activeSelf
        && _curtain != null
        && _curtain.style.display == DisplayStyle.Flex;

    public static void Show()
    {
        Ensure();
        _root.SetActive(true);
        if (_camera != null)
            _camera.enabled = true;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = (int)UiSortOrder;
        if (_tree != null)
            _tree.style.display = DisplayStyle.Flex;
        if (_curtain != null)
            _curtain.style.display = DisplayStyle.Flex;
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
            _curtain.style.display = DisplayStyle.None;
        if (_tree != null)
            _tree.style.display = DisplayStyle.None;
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
        _tree = null;
        _curtain = null;
        _loadingLabel = null;
        _loadingLocaleHookInstalled = false;
    }

    public const string LoadingOverlayTextKey = "ui.loading.overlay";

    static void BindLoadingOverlayLabel()
    {
        if (_loadingLabel == null)
        {
            Debug.LogError(
                "[WorldTransitionOverlay] WorldLoadingOverlay.uxml missing LoadingLabel for l10n.");
            return;
        }

        _loadingLabel.text = FineageLocalization.Get(LoadingOverlayTextKey);
        EnsureLoadingLocaleHook();
    }

    static void EnsureLoadingLocaleHook()
    {
        if (_loadingLocaleHookInstalled)
            return;
        _loadingLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLoadingOverlayLocaleChanged;
    }

    static void OnLoadingOverlayLocaleChanged()
    {
        if (_loadingLabel == null)
            return;
        _loadingLabel.text = FineageLocalization.Get(LoadingOverlayTextKey);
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
            camera.depth = 1000f;
            camera.useOcclusionCulling = false;

            UIDocument uiDocument = root.AddComponent<UIDocument>();
            PanelSettings panelSettings = Resources.Load<PanelSettings>(PanelSettingsResourcePath);
            if (panelSettings == null)
            {
                Debug.LogError(
                    "[WorldTransitionOverlay] PanelSettings missing at Resources/"
                    + PanelSettingsResourcePath);
            }
            else
            {
                uiDocument.panelSettings = panelSettings;
            }

            uiDocument.sortingOrder = (int)UiSortOrder;

            VisualTreeAsset overlayUxml =
                Resources.Load<VisualTreeAsset>(ZoneLoadingCatalog.OverlayUxmlResource);
            if (overlayUxml == null)
            {
                Debug.LogError(
                    "[WorldTransitionOverlay] Missing UXML at Resources/"
                    + ZoneLoadingCatalog.OverlayUxmlResource);
                throw new System.InvalidOperationException("World loading overlay UXML missing");
            }

            TemplateContainer tree = overlayUxml.Instantiate();
            tree.pickingMode = PickingMode.Ignore;
            tree.style.position = Position.Absolute;
            tree.style.left = 0f;
            tree.style.right = 0f;
            tree.style.top = 0f;
            tree.style.bottom = 0f;
            tree.style.width = Length.Percent(100f);
            tree.style.height = Length.Percent(100f);
            VisualElement curtain = tree.Q<VisualElement>("WorldTransitionCurtain");
            if (curtain == null)
            {
                Debug.LogError(
                    "[WorldTransitionOverlay] WorldLoadingOverlay.uxml missing WorldTransitionCurtain root");
                throw new System.InvalidOperationException("World loading overlay layout invalid");
            }

            if (Resources.Load<Texture2D>(ZoneLoadingCatalog.BackTextureResource) == null)
            {
                Debug.LogError(
                    "[WorldTransitionOverlay] Missing LoadingWnd.BackTex texture at Resources/"
                    + ZoneLoadingCatalog.BackTextureResource
                    + " (export "
                    + ZoneLoadingCatalog.OriginalBackTextureName
                    + " from retail systextures/L2Font.utx — see tools/interlude-extract/place_login_assets.py)");
            }

            tree.style.display = DisplayStyle.None;
            curtain.style.display = DisplayStyle.None;
            uiDocument.rootVisualElement.pickingMode = PickingMode.Ignore;
            uiDocument.rootVisualElement.Add(tree);

            _loadingLabel = tree.Q<Label>("LoadingLabel");
            BindLoadingOverlayLabel();

            _root = root;
            _camera = camera;
            _uiDocument = uiDocument;
            _tree = tree;
            _curtain = curtain;
        }
        catch
        {
            if (root != null)
                Object.DestroyImmediate(root);
            _root = null;
            _camera = null;
            _uiDocument = null;
            _tree = null;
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
        _tree = null;
        _curtain = null;
    }
}