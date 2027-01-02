using UnityEngine.UIElements;

public partial class ChatWindow
{
    static bool _chatLocaleHookInstalled;

    void EnsureChatLocaleHook()
    {
        if (_chatLocaleHookInstalled)
            return;
        _chatLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForChatWindow;
        _windowEle?.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            FineageLocalization.LanguageChanged -= OnLocaleChangedForChatWindow;
            _chatLocaleHookInstalled = false;
        });
    }

    void OnLocaleChangedForChatWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;
        L10nUiBinder.Bind(_windowEle);
    }

    public void ApplyChatWindowStaticLabels()
    {
        EnsureChatLocaleHook();
        if (_windowEle != null)
            L10nUiBinder.Bind(_windowEle);
    }
}