using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// DontDestroyOnLoad centered compact panel for client boot / login lobby load (#3518).
/// Fullscreen <see cref="WorldTransitionOverlay"/> is reserved for char-select → world entry only;
/// in-world teleports use <see cref="TeleportFadeOverlay"/>.
/// </summary>
public static class LoginStartupLoadingOverlay
{
    const string RootName = "FineageLoginStartupLoadingOverlay";
    const string PanelSettingsResourcePath = "Data/UI/_Elements/Lineage2";
    const float UiSortOrder = 32766f;

    static GameObject _root;
    static Camera _camera;
    static UIDocument _uiDocument;
    static VisualElement _tree;
    static VisualElement _panel;
    static Label _loadingLabel;
    static bool _loadingLocaleHookInstalled;

    public static bool IsVisible =>
        _root != null
        && _root.activeSelf
        && _panel != null
        && _panel.style.display == DisplayStyle.Flex;

    public const string LoadingOverlayTextKey = "ui.loading.overlay";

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
        if (_panel != null)
            _panel.style.display = DisplayStyle.Flex;
    }

    public static void Hide()
    {
        if (_root == null)
            return;
        if (_camera != null)
            _camera.enabled = false;
        if (_uiDocument != null)
            _uiDocument.sortingOrder = 0;
        if (_panel != null)
            _panel.style.display = DisplayStyle.None;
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
        _panel = null;
        _loadingLabel = null;
        _loadingLocaleHookInstalled = false;
    }

    static void BindLoadingLabel()
    {
        if (_loadingLabel == null)
        {
            Debug.LogError(
                "[LoginStartupLoadingOverlay] LoginStartupLoadingOverlay.uxml missing LoadingLabel for l10n.");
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
        FineageLocalization.LanguageChanged += OnLoadingLocaleChanged;
    }

    static void OnLoadingLocaleChanged()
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
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.cullingMask = 0;
            camera.depth = 999f;
            camera.useOcclusionCulling = false;

            UIDocument uiDocument = root.AddComponent<UIDocument>();
            PanelSettings panelSettings = Resources.Load<PanelSettings>(PanelSettingsResourcePath);
            if (panelSettings == null)
            {
                Debug.LogError(
                    "[LoginStartupLoadingOverlay] PanelSettings missing at Resources/"
                    + PanelSettingsResourcePath);
            }
            else
            {
                uiDocument.panelSettings = panelSettings;
            }

            uiDocument.sortingOrder = (int)UiSortOrder;

            VisualTreeAsset overlayUxml =
                Resources.Load<VisualTreeAsset>(LoginStartupLoadingCatalog.OverlayUxmlResource);
            if (overlayUxml == null)
            {
                Debug.LogError(
                    "[LoginStartupLoadingOverlay] Missing UXML at Resources/"
                    + LoginStartupLoadingCatalog.OverlayUxmlResource);
                throw new System.InvalidOperationException("Login startup loading overlay UXML missing");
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

            VisualElement panel = tree.Q<VisualElement>("LoginStartupLoadingPanel");
            if (panel == null)
            {
                Debug.LogError(
                    "[LoginStartupLoadingOverlay] LoginStartupLoadingOverlay.uxml missing LoginStartupLoadingPanel");
                throw new System.InvalidOperationException("Login startup loading overlay layout invalid");
            }

            if (Resources.Load<Texture2D>(LoginStartupLoadingCatalog.LogoTextureResource) == null)
            {
                Debug.LogError(
                    "[LoginStartupLoadingOverlay] Missing logo texture at Resources/"
                    + LoginStartupLoadingCatalog.LogoTextureResource
                    + " (export "
                    + LoginStartupLoadingCatalog.OriginalLogoTextureName
                    + " from retail systextures/L2Font.utx — see tools/interlude-extract/place_login_assets.py)");
            }

            tree.style.display = DisplayStyle.None;
            panel.style.display = DisplayStyle.None;
            uiDocument.rootVisualElement.pickingMode = PickingMode.Ignore;
            uiDocument.rootVisualElement.Add(tree);

            _loadingLabel = tree.Q<Label>("LoadingLabel");
            BindLoadingLabel();

            _root = root;
            _camera = camera;
            _uiDocument = uiDocument;
            _tree = tree;
            _panel = panel;
        }
        catch
        {
            if (root != null)
                Object.DestroyImmediate(root);
            _root = null;
            _camera = null;
            _uiDocument = null;
            _tree = null;
            _panel = null;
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
        _panel = null;
        _loadingLabel = null;
        _loadingLocaleHookInstalled = false;
    }
}