using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class ChatWindow : L2Window
{
    /// <summary>interface.xdat ChatWnd.ChatEditBox maxLength.</summary>
    public const int ChatEditBoxMaxLength = 100;

    private void OnDestroy()
    {
        Ready = false;
        if (_instance == this)
            _instance = null;
    }

    protected override void LoadAssets()
    {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/Chat/ChatWindow");
        _messageLabelTemplate = LoadAsset("Data/UI/_Elements/Game/Chat/MessageLabelTemplate");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        Ready = false;
        InitWindow(root);
        ChatStackLayout.PlaceChat(root, _windowEle);

        yield return new WaitForEndOfFrame();

        _chatInput = GetElementById("ChatInputField") as TextField;
        VisualElement edit = GetElementById("ChatEditBox");
        if (_chatInput == null || edit == null)
        {
            Debug.LogError("[ChatWindow] ChatInputField or ChatEditBox is missing from ChatWindow.uxml.");
        }
        else
        {
            _chatInput.RegisterCallback<FocusEvent>(OnChatInputFocus);
            _chatInput.RegisterCallback<BlurEvent>(OnChatInputBlur);
            _chatInput.maxLength = ChatEditBoxMaxLength;
            _chatInput.AddManipulator(new BlinkingCursorManipulator(_chatInput));
            _chatInputContainer = edit;
        }

        if (_windowEle.Q("ChatFilterBtn") == null)
            Debug.LogError("[ChatWindow] ChatFilterBtn is missing from ChatWindow.uxml.");
        if (_windowEle.Q("PartyMatchingBtn") == null)
            Debug.LogError("[ChatWindow] PartyMatchingBtn is missing from ChatWindow.uxml.");
        if (_windowEle.Q("MessengerBtn") == null)
            Debug.LogError("[ChatWindow] MessengerBtn is missing from ChatWindow.uxml.");
        if (_windowEle.Q("LanguageTexture") == null)
            Debug.LogError("[ChatWindow] LanguageTexture is missing from ChatWindow.uxml.");

        VisualElement resizeGrip = _windowEle.Q("ChatResizeGrip");
        if (resizeGrip == null)
        {
            Debug.LogError("[ChatWindow] ChatResizeGrip is missing from ChatWindow.uxml.");
        }
        else
        {
            var diagonalResize = new DiagonalResizeManipulator(
                resizeGrip,
                _windowEle,
                _chatWindowMinWidth,
                _chatWindowMaxWidth,
                _chatWindowMinHeight,
                _chatWindowMaxHeight,
                14.5f,
                2f);
            resizeGrip.AddManipulator(diagonalResize);
            _windowEle.RegisterCallback<GeometryChangedEvent>(_ => ChatStackResizeSync.SyncFromChat(_windowEle));
            yield return new WaitForEndOfFrame();
            diagonalResize.SnapSize();
            ChatStackResizeSync.SyncFromChat(_windowEle);
        }

        // SystemMsgWnd sits above ChatWnd inside ChatStack. Start before tabs so Flush can queue into it.
        SystemMsgWindow sysMsg = SystemMsgWindow.Ensure();
        sysMsg.AddWindow(root);
        sysMsg.AttachToChatStack(root, _windowEle);

        // TutorialBtnWnd / QuestBtnWnd anchor to ChatWnd (and to SystemMsgWnd while it is shown).
        HudNotificationButtons.Ensure().DockAboveChat(_windowEle);

        CreateTabs();

        L2InterludeHudSkinPipeline.ValidateTextures(
            InterludeHudWindowCatalog.ChatWnd,
            nameof(ChatWindow));
        L2InterludeScrollView.ValidateInterludeTextures(nameof(ChatWindow));
    }
}

/// <summary>
/// Bottom-left HUD stack holding SystemMsgWnd (top) and ChatWnd (bottom).
/// interface.xdat: SystemMsgWnd is anchored above ChatWnd with a 5 px gap (USS margin-bottom on SystemMsgWnd).
/// The stack takes the sibling slot ChatWnd had under the HUD root. Order is explicit, so it does not
/// depend on which window finishes building first, and a rebuild reuses the existing stack.
/// </summary>
public static class ChatStackLayout
{
    public const string StackName = "ChatStack";
    public const string StackClass = "il-native-chat-stack";
    const string StyleSheetResource = "Data/UI/_Elements/L2StyleSheet";

    public static VisualElement PlaceChat(VisualElement root, VisualElement chat)
    {
        if (root == null || chat == null)
        {
            Debug.LogError("[ChatStack] cannot place ChatWnd: HUD root or ChatWnd is missing.");
            return null;
        }

        VisualElement stack = EnsureStack(root, chat);
        if (chat.parent != stack)
            stack.Add(chat);
        RemoveStaleWindowInstances(root, stack, chat, "ChatWnd");

        VisualElement system = stack.Q("SystemMsgWnd") ?? root.Q("SystemMsgWnd");
        Order(stack, system, chat);
        ChatStackResizeSync.SyncFromChat(chat);
        return stack;
    }

    public static VisualElement PlaceSystemMsg(VisualElement root, VisualElement system, VisualElement chat)
    {
        if (root == null || system == null)
        {
            Debug.LogError("[ChatStack] cannot place SystemMsgWnd: HUD root or SystemMsgWnd is missing.");
            return null;
        }

        VisualElement stack = EnsureStack(root, chat ?? system);
        if (chat == null)
            chat = stack.Q("ChatWnd") ?? root.Q("ChatWnd");
        if (chat != null && chat.parent != stack)
            stack.Add(chat);
        if (system.parent != stack)
            stack.Add(system);
        RemoveStaleWindowInstances(root, stack, system, "SystemMsgWnd");
        if (chat != null)
            RemoveStaleWindowInstances(root, stack, chat, "ChatWnd");
        Order(stack, system, chat);
        if (chat != null)
            ChatStackResizeSync.SyncFromChat(chat);
        return stack;
    }

    /// <summary>UI rebuild can instantiate a new ChatWnd/SystemMsgWnd while the old one remains in the stack.</summary>
    static void RemoveStaleWindowInstances(VisualElement root, VisualElement stack, VisualElement keep, string windowName)
    {
        if (keep == null)
            return;
        foreach (VisualElement scope in new[] { stack, root })
        {
            if (scope == null)
                continue;
            foreach (VisualElement candidate in scope.Query<VisualElement>(windowName).ToList())
            {
                if (candidate != keep)
                    candidate.RemoveFromHierarchy();
            }
        }
    }

    static VisualElement EnsureStack(VisualElement root, VisualElement anchor)
    {
        List<VisualElement> stacks = root.Query<VisualElement>(StackName).ToList();
        VisualElement stack = stacks.Count > 0 ? stacks[0] : null;
        for (int i = 1; i < stacks.Count; i++)
        {
            VisualElement extra = stacks[i];
            while (extra.childCount > 0)
                stack.Add(extra[0]);
            extra.RemoveFromHierarchy();
        }

        if (stack == null)
        {
            stack = new VisualElement { name = StackName, pickingMode = PickingMode.Ignore };
            stack.AddToClassList(StackClass);
            StyleSheet sheet = Resources.Load<StyleSheet>(StyleSheetResource);
            if (sheet == null)
                Debug.LogError("[ChatStack] stylesheet '" + StyleSheetResource + "' is missing; ChatStack cannot be placed.");
            else if (!stack.styleSheets.Contains(sheet))
                stack.styleSheets.Add(sheet);

            int index = anchor != null && anchor.parent == root ? root.IndexOf(anchor) : root.childCount;
            root.Insert(index, stack);
        }

        return stack;
    }

    /// <summary>SystemMsgWnd always precedes ChatWnd inside the stack.</summary>
    static void Order(VisualElement stack, VisualElement system, VisualElement chat)
    {
        if (system == null || chat == null || system.parent != stack || chat.parent != stack)
            return;
        if (stack.IndexOf(system) > stack.IndexOf(chat))
            stack.Insert(stack.IndexOf(chat), system);
    }
}

/// <summary>
/// ChatWnd diagonal resize changes width/height on ChatWnd; SystemMsgWnd and ChatStack must stay the same width.
/// </summary>
public static class ChatStackResizeSync
{
    public static void SyncFromChat(VisualElement chat)
    {
        if (chat == null)
            return;

        float width = ReadChatWidthForSync(chat);
        if (width <= 1f)
            return;

        if (chat.parent is VisualElement stack && stack.name == ChatStackLayout.StackName)
        {
            stack.style.width = width;
            stack.style.minWidth = width;
            stack.style.maxWidth = width;
        }

        VisualElement system = chat.parent?.Q("SystemMsgWnd") ?? chat.parent?.parent?.Q("SystemMsgWnd");
        if (system != null)
        {
            system.style.width = width;
            system.style.minWidth = width;
            system.style.maxWidth = width;
        }
    }

    /// <summary>Prefer explicit style width from resize; resolved width can lag one frame behind the parent stack.</summary>
    static float ReadChatWidthForSync(VisualElement chat)
    {
        StyleLength styleWidth = chat.style.width;
        if (styleWidth.keyword == StyleKeyword.Undefined
            && styleWidth.value.unit == LengthUnit.Pixel
            && styleWidth.value.value > 1f)
            return styleWidth.value.value;

        float resolved = chat.resolvedStyle.width;
        if (resolved > 1f)
            return resolved;
        return chat.layout.width;
    }
}
