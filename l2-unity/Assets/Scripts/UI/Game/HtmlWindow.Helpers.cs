using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer;

public partial class HtmlWindow : L2PopupWindow
{
    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset(HtmlWindowCatalog.UxmlResource);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);
        HtmlWindowChrome.Apply(this, _windowEle);

        _content = GetElementByClass("content");
        _scrollView = _windowEle.Q<ScrollView>();
        _communityTopButtons = _windowEle.Q<VisualElement>("CommunityTopButtons");

        if (_content == null)
        {
            // Debug.LogError("HtmlWindow: content element not found.");
            return;
        }

        _titleLabel = _windowEle.Q<Label>(InterludeWindowTitleChrome.TitleLabelName);

        RegisterCommunityButtons();
        EnsureHtmlLocaleHook();

        if (!_normalWindowPositionInitialized && _root != null)
        {
            OnCenterScreen(_root);
            _normalWindowPositionInitialized = true;
        }
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
    }

    bool CanSend(long cooldownMs)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        if (now < _flood)
            return false;

        _flood = now + cooldownMs;
        return true;
    }
}