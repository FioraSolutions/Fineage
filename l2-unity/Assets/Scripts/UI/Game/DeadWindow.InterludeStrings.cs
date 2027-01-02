using UnityEngine;

public sealed partial class DeadWindow
{
    static bool _localeHookInstalled;

    void EnsureDeadWindowLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForDeadWindow;
    }

    void OnLocaleChangedForDeadWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        if (_pendingDie != null)
            ApplyRestartButtons(_pendingDie);
    }
}