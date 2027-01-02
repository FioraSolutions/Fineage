using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class LoginWindow
{
    protected override void LoadAssets() {
        _windowTemplate = LoadAsset("Data/UI/_Elements/Login/LoginWindow");
    }

    protected override IEnumerator BuildWindow(VisualElement root) {
        InitWindow(root);

        yield return new WaitForEndOfFrame();

        _labelError = (Label)GetElementById("LabelError");
        _loginFrame = root.Q<VisualElement>("LoginFrame");
        _loginButton = (Button) GetElementById("LoginButton");
        if (_loginButton != null)
        {
            _loginButton.AddManipulator(new ButtonClickSoundManipulator(_loginButton));
            _loginButton.RegisterCallback<ClickEvent>(evt => LoginButtonPressed());
        }
        SetLoginBusy(false);

        Button exitButton = (Button)GetElementById("ExitButton");
        if (exitButton != null)
        {
            exitButton.AddManipulator(new ButtonClickSoundManipulator(exitButton));
            exitButton.RegisterCallback<ClickEvent>(evt => ExitButtonPressed());
        }

        _userInput = (TextField) GetElementById("UserInputField");
        _userInput.RegisterCallback<FocusEvent>((evt) => OnInputFocus(evt, _userInput));
        _userInput.RegisterCallback<BlurEvent>((evt) => OnInputBlur(evt, _userInput));
        _userInput.maxLength = 16;
        _userInput.RegisterValueChangedCallback(OnLoginInputChanged);

        _userInput.AddManipulator(new BlinkingCursorManipulator(_userInput));
        _userInput.RegisterCallback<KeyDownEvent>((evt) => OnKeyPressed(evt, _userInput));

        _passwordInput = (TextField)GetElementById("PasswordInputField");
        _passwordInput.RegisterCallback<FocusEvent>((evt) => OnInputFocus(evt, _passwordInput));
        _passwordInput.RegisterCallback<BlurEvent>((evt) => OnInputBlur(evt, _passwordInput));
        _passwordInput.maxLength = 16;

        _passwordInput.AddManipulator(new BlinkingCursorManipulator(_passwordInput));
        _passwordInput.RegisterCallback<KeyDownEvent>((evt) => OnKeyPressed(evt, _passwordInput));

        // One Fineage mark — extra L2Logo nodes (re-entrant AddWindow / old Lineage2_Login) ghost the II.
        var logos = root.Query<VisualElement>("L2Logo").ToList();
        _logo = null;
        for (int i = 0; i < logos.Count; i++)
        {
            if (logos[i] == null)
                continue;
            if (_logo == null)
            {
                _logo = logos[i];
                _logo.style.display = DisplayStyle.Flex;
                continue;
            }

            logos[i].RemoveFromHierarchy();
        }

        _rememberToggle = root.Q<Toggle>("RememberToggle");
        if (_rememberToggle != null)
        {
            // Not an original NCAuthWnd control (Login.json deviations): drawn with the option-window checkbox.
            L10nUiBinder.SetText(_rememberToggle, "ui.login.remember");
            _rememberToggle.RegisterValueChangedCallback(evt =>
            {
                if (!evt.newValue)
                    StoreRemembered(false, null, null);
            });
        }

        LoadRemembered();

        PrepareLoginChrome();
        WireLoginMenu(root);
        new LoginLanguageSwitcher(_windowEle).Mount();
        WireStatusLine();

        // Inline styles beat Unity's default TextField chrome and any password-only padding.
        ApplyLoginFieldMetrics(_userInput);
        ApplyLoginFieldMetrics(_passwordInput);
        _userInput.schedule.Execute(() => {
            ApplyLoginFieldMetrics(_userInput);
            ApplyLoginFieldMetrics(_passwordInput);
        });

        _userInput.Focus();
    }

    // Native flex layout lives in UXML/USS (.il-native-* primitives). InterludeWindowLayout.Apply is not used:
    // it instantiates the extracted NCAuthWnd / NCLoginFunctionWnd controls on top of the UXML ones and
    // re-applies their rects on every geometry change.
    void PrepareLoginChrome()
    {
        if (_rememberToggle != null)
            ApplyRememberCheckboxArt(_rememberToggle);
    }

    static void ApplyRememberCheckboxArt(Toggle toggle)
    {
        // Own element: Unity's toggle checkmark stays hidden while unchecked in the runtime theme.
        VisualElement mark = toggle.Q("RememberBox");
        if (mark == null)
        {
            mark = new VisualElement { name = "RememberBox", pickingMode = PickingMode.Ignore };
            mark.AddToClassList("il-login-remember-box");
            mark.AddToClassList("il-native-checkbox-box");
            toggle.Insert(0, mark);
        }

        mark.style.width = 16f;
        mark.style.height = 16f;
        mark.style.minWidth = 16f;
        mark.style.minHeight = 16f;
        mark.style.display = DisplayStyle.Flex;
        mark.style.visibility = Visibility.Visible;
        mark.style.opacity = 1f;
        mark.style.marginRight = 6f;
        if (mark.parent == toggle && toggle.IndexOf(mark) != 0)
            toggle.Insert(0, mark);

        VisualElement input = toggle.Q(className: "unity-toggle__input");
        if (input != null)
            input.style.display = DisplayStyle.None;

    }

    // The status line lives inside the frame, below Login/Exit. The frame is pinned by its top edge
    // (.il-login .il-login-frame: position absolute, top 50%, translate -128px -54px) and has height: auto,
    // so it grows downward only while a message is shown; the top edge and all controls stay put.
    void WireStatusLine()
    {
        if (_loginFrame == null)
            throw new InvalidOperationException("LoginWindow.uxml has no LoginFrame element.");
        if (_labelError == null)
            throw new InvalidOperationException("LoginWindow.uxml has no LabelError element.");

        UpdateStatusLayout();
    }

    void UpdateStatusLayout()
    {
        if (_loginFrame == null || _labelError == null)
            return;

        bool hasText = !string.IsNullOrEmpty(_labelError.text);
        _labelError.style.display = hasText ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void OnKeyPressed(KeyDownEvent evt, TextField input) {
        KeyCode keyCode = evt.keyCode;
        if (keyCode == KeyCode.Tab) {
            if (input == _passwordInput) {
                _userInput.Focus();
            } else {
                _passwordInput.Focus();
            }

            evt.PreventDefault();

        } else if (keyCode == KeyCode.Return || keyCode == KeyCode.KeypadEnter) {
            AudioPacketServices.Audio.PlayUISound(InterfaceWindowSounds.ButtonClickToken);
            LoginButtonPressed();
            evt.PreventDefault();
        }
    }

    private void OnLoginInputChanged(ChangeEvent<string> evt) {
        string username = evt.newValue;

        // Regex pattern: ^[a-zA-Z0-9]{1,16}$
        // This allows only alphanumeric characters, 1-16 characters long
        Regex regex = new Regex(@"^[a-zA-Z0-9]{0,16}$");

        if (!regex.IsMatch(username)) {
            // If the input doesn't match the regex, revert to the previous value
            string previous = evt.previousValue ?? string.Empty;
            _userInput.SetValueWithoutNotify(previous);
            // The edit handler keeps the cursor it advanced for the rejected character; leaving it
            // past the end makes the next keystroke throw ArgumentOutOfRangeException in String.Insert.
            _userInput.cursorIndex = previous.Length;
            _userInput.selectIndex = previous.Length;
        }
    }

    private void OnInputFocus(FocusEvent evt, VisualElement input) {
        if (!input.ClassListContains("highlighted")) {
            input.AddToClassList("highlighted");
        }
    }

    // ID and PWD must share one box: Unity's password TextField keeps extra inline padding USS cannot clear.
    private static void ApplyLoginFieldMetrics(TextField field) {
        if (field == null)
            return;

        field.Query(className: BaseField<string>.labelUssClassName).ForEach(label => {
            label.style.display = DisplayStyle.None;
        });

        // The field fills its .il-native-input box (128x17 including the 1px border).
        field.style.width = StyleKeyword.Auto;
        field.style.minWidth = 0;
        field.style.maxWidth = StyleKeyword.None;
        field.style.flexGrow = 1;
        field.style.height = 17;
        field.style.minHeight = 0;
        field.style.maxHeight = 17;
        field.style.marginTop = 0;
        field.style.marginRight = 0;
        field.style.marginBottom = 0;
        field.style.marginLeft = 0;
        field.style.paddingTop = 0;
        field.style.paddingRight = 0;
        field.style.paddingBottom = 0;
        field.style.paddingLeft = 0;
        field.style.borderTopWidth = 0;
        field.style.borderRightWidth = 0;
        field.style.borderBottomWidth = 0;
        field.style.borderLeftWidth = 0;

        ZeroLoginFieldChrome(field);

        bool foundText = false;
        field.Query(className: TextElement.ussClassName).ForEach(text => {
            if (text.ClassListContains(BaseField<string>.labelUssClassName))
                return;
            foundText = true;
            text.style.paddingLeft = 6;
            text.style.paddingRight = 4;
        });
        if (foundText)
            return;

        VisualElement textInput = field.Q("unity-text-input");
        if (textInput == null)
            textInput = field.Q(className: TextField.inputUssClassName);
        if (textInput == null)
            return;

        textInput.style.paddingLeft = 6;
        textInput.style.paddingRight = 4;
    }

    private static void ZeroLoginFieldChrome(VisualElement element) {
        int count = element.childCount;
        for (int i = 0; i < count; i++) {
            VisualElement child = element[i];
            child.style.marginTop = 0;
            child.style.marginRight = 0;
            child.style.marginBottom = 0;
            child.style.marginLeft = 0;
            child.style.paddingTop = 0;
            child.style.paddingRight = 0;
            child.style.paddingBottom = 0;
            child.style.paddingLeft = 0;
            child.style.borderTopWidth = 0;
            child.style.borderRightWidth = 0;
            child.style.borderBottomWidth = 0;
            child.style.borderLeftWidth = 0;
            if (child.ClassListContains(BaseField<string>.labelUssClassName))
                child.style.display = DisplayStyle.None;
            ZeroLoginFieldChrome(child);
        }
    }
}
