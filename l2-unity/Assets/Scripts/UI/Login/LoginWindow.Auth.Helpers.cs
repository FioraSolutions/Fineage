using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class LoginWindow
{
    public virtual void ShowErrorText(string text)
    {
        ShowStatusText(text);
        // Failures / clear — allow another attempt. In-flight status uses ShowStatusText only.
        SetLoginBusy(false);
    }

    public void ShowStatusText(string text)
    {
        if (_labelError == null)
            return;
        _labelError.text = text ?? string.Empty;
        UpdateStatusLayout();
    }

    public override void HideWindow() {
        base.HideWindow();
        if (_logo != null)
            _logo.style.display = DisplayStyle.None;
    }

    public override void ShowWindow() {
        base.ShowWindow();
        if (_logo != null)
            _logo.style.display = DisplayStyle.Flex;
        SetLoginBusy(false);
        _userInput?.Focus();
    }

    void StoreRemembered(bool remember, string account, string password)
    {
        if (!remember)
        {
            LoginRememberStore.Clear();
            return;
        }

        LoginRememberStore.Save(account ?? "", password ?? "");
    }

    void LoadRemembered()
    {
        string account;
        string password;
        bool haveSaved = LoginRememberStore.TryLoad(out account, out password);
        if (_rememberToggle != null)
            _rememberToggle.SetValueWithoutNotify(haveSaved);
        if (!haveSaved || _userInput == null || _passwordInput == null)
            return;
        _userInput.SetValueWithoutNotify(account ?? "");
        _passwordInput.SetValueWithoutNotify(password ?? "");
    }
}
