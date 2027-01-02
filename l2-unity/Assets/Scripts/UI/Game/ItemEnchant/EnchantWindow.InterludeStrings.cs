using UnityEngine;

public partial class EnchantWindow
{
    static bool _localeHookInstalled;

    void EnsureEnchantLocaleHook()
    {
        if (_localeHookInstalled)
            return;
        _localeHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForEnchantWindow;
    }

    void OnLocaleChangedForEnchantWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyButtonLabels();
        if (_session.IsOpen && _session.CanSelect)
            SetStatusText(GetChooseTargetPrompt());
        else if (_session.IsOpen && _selectItem != null)
            SetStatusText(NetEnchant.WithLevel(_selectItem.GetName(), _selectItem.EnchantLevel));

        if (_session.IsOpen && _scrollItem != null
            && TryGetSysstring(ItemEnchantSessionState.SysStringTitle, out string sysTitle))
        {
            SetWindowTitle(ItemEnchantSessionState.FormatWindowTitle(sysTitle, _scrollItem.GetName()));
        }
    }

    public void EnsureEnchantStaticLabelsHook() => EnsureEnchantLocaleHook();

    public static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[ItemEnchantWnd] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", System.StringComparison.Ordinal))
        {
            Debug.LogError(
                "[ItemEnchantWnd] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}