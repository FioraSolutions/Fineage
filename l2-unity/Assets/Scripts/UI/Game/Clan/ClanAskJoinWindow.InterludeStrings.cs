using UnityEngine;
using UnityEngine.UIElements;

public partial class ClanAskJoinWindow
{
    static bool _clanAskLocaleHookInstalled;
    string _requestorName;
    string _clanName;
    bool _hasInvitation;

    void EnsureClanAskLocaleHook()
    {
        if (_clanAskLocaleHookInstalled)
            return;
        _clanAskLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForClanAskJoin;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForClanAskJoin;
            _clanAskLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForClanAskJoin()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        ApplyClanAskJoinChrome();
        if (_hasInvitation)
            PaintInvitationBody();
    }

    public void ApplyClanAskJoinChrome()
    {
        EnsureClanAskLocaleHook();
        string title = ResolveClanAskJoinTitle();
        if (!string.IsNullOrEmpty(title))
            InterludeWindowTitleChrome.SetRuntimeWindowTitle(_windowEle, title);
        ApplyClanAskJoinStaticLabels(_windowEle);
    }

    public static string ResolveClanAskJoinTitle()
    {
        string title = L10n.Get(ClanAskJoinWindowCatalog.UiKeyTitle);
        if (string.IsNullOrEmpty(title) || title == ClanAskJoinWindowCatalog.UiKeyTitle)
        {
            Debug.LogError(
                "[ClanAskJoinWindow] missing UI localization key \""
                + ClanAskJoinWindowCatalog.UiKeyTitle
                + "\" for window title.");
            return string.Empty;
        }

        return title;
    }

    public static void ApplyClanAskJoinStaticLabels(VisualElement root)
    {
        if (root == null)
            return;

        VisualElement host = root.name == "ClanAskJoinWnd" ? root : root.Q("ClanAskJoinWnd") ?? root;
        TryApplyButton(host, "YesButton", ClanAskJoinWindowCatalog.SysstringButtonYes);
        TryApplyButton(host, "NoButton", ClanAskJoinWindowCatalog.SysstringButtonNo);
    }

    void PaintInvitationBody()
    {
        if (_invitationText == null)
            return;
        _invitationText.text = FormatInvitationMessage(_requestorName, _clanName);
    }

    public static string FormatInvitationMessage(string requestorName, string clanName)
    {
        if (string.IsNullOrEmpty(requestorName))
        {
            Debug.LogError("[ClanAskJoinWindow] AskJoin invitation missing requestor name for sysmsg 67.");
            return string.Empty;
        }

        if (string.IsNullOrEmpty(clanName))
        {
            Debug.LogError("[ClanAskJoinWindow] AskJoin invitation missing clan name for sysmsg 67.");
            return string.Empty;
        }

        return InterludeSystemMsgFormat.Format(ClanAskJoinWindowCatalog.SysMsgInvitation, requestorName, clanName);
    }

    static void TryApplyButton(VisualElement root, string buttonName, int sysstringId)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null)
            return;
        try
        {
            InterludeButtonLabel.Apply(button, sysstringId, "ClanAskJoinWindow");
        }
        catch (InterludeDataMissingException ex)
        {
            Debug.LogError("[ClanAskJoinWindow] " + ex.Message);
        }
    }
}