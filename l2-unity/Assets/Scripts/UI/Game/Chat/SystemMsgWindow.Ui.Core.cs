using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class SystemMsgWindow : L2Window
{
    /// <summary>
    /// ChatWindow.BuildWindow: put SystemMsgWnd into ChatStack directly above ChatWnd.
    /// Position comes from the stack flex layout, not from worldBound math.
    /// </summary>
    public void AttachToChatStack(VisualElement root, VisualElement chatWindow)
    {
        _chatAnchor = chatWindow;
        if (_windowEle != null)
            ChatStackLayout.PlaceSystemMsg(root, _windowEle, chatWindow);
        NotifyAnchor();
    }

    void NotifyAnchor()
    {
        if (_windowEle == null)
            return;
        // SystemMsgWnd.uc OnShow/OnHide → ChangeAnchorEffectButton: the notification buttons follow this window
        // while it has lines, and fall back to ChatWnd when it is empty (hidden).
        TutorialPacketServices.Buttons?.SetSystemMsgAnchor(_windowEle);
    }
}
