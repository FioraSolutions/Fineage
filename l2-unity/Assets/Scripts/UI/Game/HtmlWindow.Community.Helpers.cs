using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer;

public partial class HtmlWindow
{
    public bool IsCommunityBoardShowing =>
        _isCommunityBoardOpen && _windowEle != null && _windowEle.style.display == DisplayStyle.Flex;

    /// <summary>Interlude Alt+B / System Menu → Community: toggle board or request HTML from zone.</summary>
    public void OnCommunityBoardHotkey()
    {
        if (_windowEle == null)
        {
            Debug.LogError("[HtmlWindow] OnCommunityBoardHotkey: window is not built.");
            return;
        }

        if (IsCommunityBoardShowing)
            ToggleCommunityBoard(close: true);
        else
            ZoneCommands.Send(new RequestShowBoardCommand());
    }

    public void ToggleCommunityBoard(bool close)
    {
        if (_windowEle == null)
        {
            // Debug.LogError("HtmlWindow: _windowEle is null.");
            return;
        }

        if (close && _isCommunityBoardOpen && _windowEle.style.display == DisplayStyle.Flex)
        {
            _windowEle.style.display = DisplayStyle.None;
            _isCommunityBoardOpen = false;

            if (_mouseOverDetection != null)
                _mouseOverDetection.Disable();

            // Debug.Log("Community board closed with B");
            return;
        }

        ApplyCommunityBoardMode();
        RenderHtml(_communityHtml, ResolveCommunityBoardTitle());

        _windowEle.style.display = DisplayStyle.Flex;

        if (_mouseOverDetection != null)
            _mouseOverDetection.Enable();

        BringToFront();

        // Debug.Log("Community board opened with B");
    }

    private void ApplyNormalWindowMode()
    {
        _isCommunityBoardOpen = false;

        if (_communityTopButtons != null)
            _communityTopButtons.style.display = DisplayStyle.None;

        if (_scrollView != null)
        {
            _scrollView.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
            _scrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _scrollView.style.top = Length.Percent(13);
            _scrollView.style.height = Length.Percent(84);
            _scrollView.style.width = Length.Percent(93);
            _scrollView.style.left = StyleKeyword.Auto;
        }

        if (_windowEle != null)
        {
            _windowEle.style.width = 340;
            _windowEle.style.height = 400;
            _windowEle.style.maxWidth = 340;
            _windowEle.style.maxHeight = StyleKeyword.None;

            _windowEle.style.bottom = StyleKeyword.Auto;
            _windowEle.style.translate = new Translate(0, 0);

            if (!_normalWindowPositionInitialized && _root != null)
            {
                OnCenterScreen(_root);
                _normalWindowPositionInitialized = true;
            }
        }
    }

    private void ApplyCommunityBoardMode()
    {
        _isCommunityBoardOpen = true;

        if (_communityTopButtons != null)
            _communityTopButtons.style.display = DisplayStyle.Flex;

        if (_scrollView != null)
        {
            _scrollView.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _scrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _scrollView.style.top = 85;
            _scrollView.style.height = Length.Percent(74);
            _scrollView.style.width = Length.Percent(93);
            _scrollView.style.left = Length.Percent(3.5f);
        }

        if (_windowEle != null)
        {
            _windowEle.style.width = 850;
            _windowEle.style.height = 650;
            _windowEle.style.maxWidth = 850;
            _windowEle.style.maxHeight = 650;

            _windowEle.style.bottom = StyleKeyword.Auto;
            _windowEle.style.translate = new Translate(0, 0);

            if (!_communityBoardPositionInitialized && _root != null)
            {
                OnCenterScreen(_root);
                _communityBoardPositionInitialized = true;
            }
        }

        ApplyCommunityBoardTitleChrome();
    }
}
