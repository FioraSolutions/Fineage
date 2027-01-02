using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class PartyMemberListWindow
{
    static bool _partyLocaleHookInstalled;
    Label _optionCheckLabel;

    void EnsurePartyLocaleHook()
    {
        if (_partyLocaleHookInstalled)
            return;
        _partyLocaleHookInstalled = true;
        FineageLocalization.LanguageChanged += OnLocaleChangedForPartyWindow;
    }

    void OnLocaleChangedForPartyWindow()
    {
        if (_windowEle == null || _windowEle.panel == null)
            return;

        ApplyPartyOptionStaticLabels();
        RefreshBuffTooltipsForLocale();
    }

    public void ApplyPartyWindowStaticLabels()
    {
        EnsurePartyLocaleHook();
        ApplyPartyOptionStaticLabels();
        RefreshBuffTooltipsForLocale();
    }

    void ApplyPartyOptionStaticLabels()
    {
        if (_optionHost == null)
            return;

        if (TryGetSysstring(PartyMemberListWindowCatalog.SysstringPartyWindowOptions, out string title))
        {
            Label layoutTitle = FindInHost(_optionHost, "txtTitle") as Label;
            if (layoutTitle != null)
                layoutTitle.text = title;
        }

        if (_optionCheckLabel != null
            && TryGetSysstring(PartyMemberListWindowCatalog.SysstringSmallPartyWindow, out string checkLabel))
            _optionCheckLabel.text = checkLabel;
    }

    void RefreshBuffTooltipsForLocale()
    {
        string text = BuffTooltipText();
        foreach (System.Collections.Generic.KeyValuePair<Button, TooltipManipulator> pair in _tooltips)
            pair.Value.SetText(text);
    }

    static bool TryGetSysstring(int sysstringId, out string text)
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            Debug.LogError(
                "[PartyWnd] TablePacketServices.SysStrings is not loaded; sysstring "
                + sysstringId
                + " cannot be painted (table path=\""
                + InterludeButtonLabel.TablePath
                + "\").");
            text = null;
            return false;
        }

        text = table.Get(sysstringId);
        if (string.IsNullOrEmpty(text) || text.StartsWith("[text ", StringComparison.Ordinal))
        {
            Debug.LogError(
                "[PartyWnd] missing sysstring id="
                + sysstringId
                + " in table path=\""
                + InterludeButtonLabel.TablePath
                + "\".");
            return false;
        }

        return true;
    }
}