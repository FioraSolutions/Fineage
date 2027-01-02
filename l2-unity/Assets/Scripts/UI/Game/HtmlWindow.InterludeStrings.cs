using UnityEngine;
using UnityEngine.UIElements;

public partial class HtmlWindow
{
    static bool _htmlLocaleHookInstalled;

    public const string CommunityBoardTitleKey = HtmlWindowCatalog.CommunityBoardTitleKey;

    void EnsureHtmlLocaleHook()
    {
        if (_htmlLocaleHookInstalled)
            return;
        _htmlLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForHtmlWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForHtmlWindow;
            _htmlLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForHtmlWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        if (_isCommunityBoardOpen)
            SetWindowTitle(ResolveCommunityBoardTitle());
    }

    public static string ResolveCommunityBoardTitle()
    {
        string title = L10n.Get(CommunityBoardTitleKey);
        if (string.IsNullOrEmpty(title) || title == CommunityBoardTitleKey)
        {
            Debug.LogError(
                "[HtmlWindow] missing UI localization key \""
                + CommunityBoardTitleKey
                + "\" for community board title.");
            return string.Empty;
        }

        return title;
    }

    void ApplyCommunityBoardTitleChrome()
    {
        EnsureHtmlLocaleHook();
        SetWindowTitle(ResolveCommunityBoardTitle());
    }
}