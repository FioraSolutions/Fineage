using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class ClanAskJoinWindow : L2PopupWindow
{
    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(ClanAskJoinWindowCatalog.UxmlResource);
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
        OnCenterScreen(root);
        if (_pendingShow)
        {
            _pendingShow = false;
            if (_invitationText != null && !string.IsNullOrEmpty(_pendingText))
            {
                _invitationText.text = _pendingText;
                _hasInvitation = true;
            }
            ShowWindow();
        }
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        ClanAskJoinWindowChrome.Apply(this, _windowEle, ResolveClanAskJoinTitle());
        ApplyClanAskJoinChrome();
        _progressBar = GetElementById("ProgressGauge");
        _invitationText = (Label)GetElementById("invitationText");
        _yesButton = (Button)GetElementById("YesButton");
        _noButton = (Button)GetElementById("NoButton");
        _yesButton.RegisterCallback<ClickEvent>(OnYesClicked);
        _noButton.RegisterCallback<ClickEvent>(OnNoClicked);
    }
}
