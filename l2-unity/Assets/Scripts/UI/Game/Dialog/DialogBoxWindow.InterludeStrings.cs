public partial class DialogBoxWindow
{
    static bool _localeHookInstalled;

    void EnsureDialogLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForDialogBox;
    }

    void OnLocaleChangedForDialogBox()
    {
        if (_windowEle == null)
            return;

        ApplyButtonLabels();
    }
}