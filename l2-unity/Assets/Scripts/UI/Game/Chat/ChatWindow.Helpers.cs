using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ChatWindow : L2Window
{
    private void OnDestroy()
    {
        Ready = false;
        if (_instance == this)
            _instance = null;
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/Chat/ChatWindow");
        _tabTemplate = LoadAsset("Data/UI/_Elements/Game/Chat/ChatTab");
        _messageLabelTemplate = LoadAsset("Data/UI/_Elements/Game/Chat/MessageLabelTemplate");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        Ready = false;
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        InterludeWindowLayout.Apply(_windowEle, "ChatWnd");
        ApplyInterludeChatChrome(_windowEle);

        _chatInput = GetElementById("ChatInputField") as TextField;
        VisualElement edit = GetElementById("ChatEditBox");
        if (_chatInput == null || edit == null)
        {
            Debug.LogError("[ChatWindow] ChatInputField or ChatEditBox is missing from the extracted layout.");
        }
        else
        {
            if (_chatInput.parent != edit)
                edit.Add(_chatInput);
            _chatInput.style.position = Position.Absolute;
            _chatInput.style.left = 0f;
            _chatInput.style.top = 0f;
            _chatInput.style.right = 0f;
            _chatInput.style.bottom = 0f;
            _chatInput.style.marginLeft = 0f;
            _chatInput.style.marginRight = 0f;
            _chatInput.style.marginTop = 0f;
            _chatInput.style.marginBottom = 0f;
            _chatInput.RegisterCallback<FocusEvent>(OnChatInputFocus);
            _chatInput.RegisterCallback<BlurEvent>(OnChatInputBlur);
            int limit = InterludeWindowLayout.ControlMaxLength("ChatWnd", "ChatEditBox");
            if (limit <= 0)
                Debug.LogError("[ChatWindow] ChatEditBox has no maxLength in the extracted layout.");
            else
                _chatInput.maxLength = limit;
            _chatInput.AddManipulator(new BlinkingCursorManipulator(_chatInput));
            _chatInputContainer = edit;
        }

        // SystemMsgWnd sits above ChatWnd. Start before tabs so Flush can queue into it.
        SystemMsgWindow sysMsg = SystemMsgWindow.Ensure();
        sysMsg.AddWindow(root);
        sysMsg.DockAboveChat(_windowEle);

        // TutorialBtnWnd / QuestBtnWnd anchor to ChatWnd (and to SystemMsgWnd while it is shown).
        HudNotificationButtons.Ensure().DockAboveChat(_windowEle);

        CreateTabs();

        yield return new WaitForEndOfFrame();
        SystemMsgWindow.Ensure()?.SyncDock();
        yield return null;
        SystemMsgWindow.Ensure()?.SyncDock();
        L2InterludeHudSkinPipeline.ValidateTextures(
            InterludeHudWindowCatalog.ChatWnd,
            nameof(ChatWindow));
        L2InterludeScrollView.ValidateInterludeTextures(nameof(ChatWindow));
    }

    /// <summary>
    /// Interlude C6 ChatWnd bottom-left chrome (#1954):
    /// Hammer (<c>ChatFilterBtn</c>) at (5, bottom 5), English IME <c>A</c> (<c>LanguageTexture</c>)
    /// at (24, bottom 5), <c>MessengerBtn</c> left of the tab row at (5, bottom 24).
    /// Hides <c>PartyMatchingBtn</c> which collided at (5, bottom 5) in the Korean xdat dump.
    /// </summary>
    public static void ApplyInterludeChatChrome(VisualElement chatRoot)
    {
        if (chatRoot == null)
            return;

        VisualElement partyMatch = chatRoot.Q("PartyMatchingBtn");
        if (partyMatch != null)
            partyMatch.style.display = DisplayStyle.None;

        VisualElement filterBtn = chatRoot.Q("ChatFilterBtn");
        if (filterBtn != null)
        {
            filterBtn.style.left = 5f;
            filterBtn.style.bottom = 5f;
            filterBtn.style.top = StyleKeyword.Auto;
        }

        VisualElement langTex = chatRoot.Q("LanguageTexture");
        if (langTex != null)
        {
            langTex.style.left = 24f;
            langTex.style.bottom = 5f;
            langTex.style.top = StyleKeyword.Auto;
            L2SlotIconView.TrySetResourcesBackground(langTex, "Data/UI/Chat/chatting_imeen");
        }
    }
}
