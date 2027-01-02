using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    /// <summary>
    /// <c>DialogBox.uc OnLoad</c> runs once per process: the modal is a single element reused by every
    /// caller, exactly like the original (a second <c>ShowDialog</c> while one is up logs "DialogBox in Use").
    /// <para>
    /// The gate itself is <see cref="InterludeModalGate"/>: it is claimed before any id or callback is
    /// written, so a refused caller leaves the visible question untouched.
    /// </para>
    /// </summary>
    private readonly InterludeModalGate _gate = new InterludeModalGate();

    /// <summary>
    /// <c>DialogBox.uc ShowDialog</c> gate, checked by the public entry points before they write the id and
    /// callbacks.
    /// </summary>
    public bool InUse => _gate.InUse;

    /// <summary>
    /// True while the question raised with <paramref name="id"/> is the one on screen. The request windows ask
    /// this instead of keeping their own "my dialog is open" flag — the gate already holds the id, and a second
    /// copy drifted from it whenever the dialog was dismissed by a timeout.
    /// </summary>
    public bool IsShowing(int id) => _gate.InUse && _gate.Id == id;

    /// <summary><c>DialogSetID</c> — identifies the request the answer belongs to.</summary>
    public void SetId(int id) => _pendingId = id;

    /// <summary><c>DialogSetParamInt</c> — style 7 timeout, style 6 "all" count.</summary>
    public void SetParamInt(int param) => _paramInt = param;

    /// <summary>
    /// <c>DialogShow(Style, Message)</c>. <paramref name="message"/> is the fully substituted sysstring;
    /// callers use <see cref="InterludeSystemMsgFormat.Format"/> so the <c>$s1</c>/<c>$c1</c> placeholders are
    /// never shown.
    /// </summary>
    public void ShowDialog(DialogBoxStyle style, string message)
    {
        if (!_gate.TryBegin(_pendingId, (int)style))
        {
            // DialogBox.uc ShowDialog: "Error!! DialogBox in Use" and return — the second dialog is refused,
            // never stacked, and the visible question keeps its id, style and callbacks. A busy modal is a
            // normal retail branch (a trade ask arriving over a stack count), not missing data, so it is
            // reported and refused rather than raised into the packet handler.
            Debug.LogWarning(
                "[DialogBox] Error!! DialogBox in Use: id " + _gate.Id + " (style " + _gate.Style
                + ") is still open, refusing style " + (int)style + ".");
            return;
        }

        if (_windowEle == null)
        {
            _gate.End();
            throw new InterludeDataMissingException(
                "window", DialogBoxWindow.LayoutName, "DialogBoxWindow",
                "Style " + (int)style + " cannot be shown: the window was never built.");
        }

        SetStyle(style);
        ApplyMessage(message);

        base.ShowWindow();
        _container?.BringToFront();
        RegisterOpenedWindow();

        if (style == DialogBoxStyle.Progress)
            StartCountdown(_paramInt);
    }

    /// <summary>
    /// The style switch from <c>DialogBox.uc SetWindowStyle</c>: every control is hidden first, then the
    /// style shows what it needs and the window shrinks to DialogBody (NumberPad keeps the wide root).
    /// </summary>
    private void SetStyle(DialogBoxStyle style)
    {
        HideControl(_okButton);
        HideControl(_cancelButton);
        HideControl(_centerOkButton);
        HideControl(_progress);
        HideControl(_readingText);
        HideControl(_numberPad);

        HideControl(_edit);

        switch (style)
        {
            case DialogBoxStyle.Confirm:
            case DialogBoxStyle.ConfirmText:
            case DialogBoxStyle.Progress:
                ShowControl(_okButton);
                ShowControl(_cancelButton);
                break;
            case DialogBoxStyle.Text:
                ShowControl(_okButton);
                ShowControl(_cancelButton);
                ShowControl(_edit);
                EnsureTextEditField();
                break;
            case DialogBoxStyle.Alert:
            case DialogBoxStyle.Info:
                ShowControl(_centerOkButton);
                break;
            case DialogBoxStyle.TextAlert:
                ShowControl(_centerOkButton);
                ShowControl(_readingText);
                break;
            case DialogBoxStyle.NumberPad:
                ShowControl(_okButton);
                ShowControl(_cancelButton);
                // DialogBox.uc SetWindowStyle case 6 shows DialogBox.NumberPad; HideAll() above hid it, so
                // every other style must leave it hidden or the pad hangs off the right of the dialog.
                ShowControl(_numberPad);
                // DialogBoxEdit is the style 6 count field only; every other style leaves it hidden.
                ShowControl(_edit);
                break;
        }

        if (style == DialogBoxStyle.Progress)
            ShowControl(_progress);

        // DialogBox.uc SetWindowSize("DialogBox", bodyRect.nWidth(, + numpadRect.nWidth for style 6), height).
        // The panel clips Calculate12_back, so the narrow panel shows only the 306 px body art.
        bool wide = style == DialogBoxStyle.NumberPad;
        if (_windowEle != null)
        {
            if (wide)
                _windowEle.AddToClassList(WideClass);
            else
                _windowEle.RemoveFromClassList(WideClass);
        }

        ApplyAnchor(style);
    }

    private const string WideClass = "il-native-dialog-wide";
    private const string BottomAnchorClass = "il-native-dialog-root-bottom";

    /// <summary>
    /// <c>DialogBox.uc SetWindowStyle</c> ends with <c>SetAnchor</c>: style 7 (the timed question) sits on the
    /// <c>BottomCenter</c> of the screen, every other style is centred. The fullscreen flex host does the
    /// placement: centred by default, <c>justify-content: flex-end</c> for style 7.
    /// </summary>
    private void ApplyAnchor(DialogBoxStyle style)
    {
        if (_container == null)
        {
            throw new InterludeDataMissingException(
                "window", ContainerName, "DialogBoxWindow",
                "Style " + (int)style + " cannot be anchored without the fullscreen DialogBox host.");
        }

        if (style == DialogBoxStyle.Progress)
            _container.AddToClassList(BottomAnchorClass);
        else
            _container.RemoveFromClassList(BottomAnchorClass);
    }

    private void ApplyMessage(string message)
    {
        string text = message ?? "";
        if (_text != null)
        {
            _text.text = text;
            _text.style.whiteSpace = WhiteSpace.Normal;
            _text.style.unityTextAlign = TextAnchor.UpperLeft;
        }

        SetReadingText("");
    }

    /// <summary>Replaces the visible question while the modal gate is active (language switch).</summary>
    public bool TryRefreshVisibleMessage(string message)
    {
        if (!_gate.InUse || _text == null)
            return false;

        ApplyMessage(message);
        return true;
    }

    private void SetReadingText(string text)
    {
        if (_readingText != null)
            _readingText.text = text ?? "";
    }

    private static void ShowControl(VisualElement element)
    {
        if (element != null)
            element.style.display = DisplayStyle.Flex;
    }

    private static void HideControl(VisualElement element)
    {
        if (element != null)
            element.style.display = DisplayStyle.None;
    }

    /// <summary>
    /// <c>DialogBox.uc OnClickButton OKButton / CenterOKButton</c>. <c>ExecuteEvent(1710)</c> reaches the
    /// caller with <c>DialogIsMine()</c> true and the id the caller set.
    /// </summary>
    private void HandleOk()
    {
        if (!InUse)
            return;

        int id = _gate.Id;
        Action<int, string> ok = _onOk;
        Action<int, int> count = _onCount;
        string answer = CurrentEditText();

        Dismiss();
        ok?.Invoke(id, answer);
        count?.Invoke(id, ParseCount(answer));
    }

    /// <summary><c>DialogBox.uc OnClickButton CancelButton</c> → <c>ExecuteEvent(1720)</c>.</summary>
    private void HandleCancel()
    {
        if (!InUse)
            return;

        int id = _gate.Id;
        Action<int> cancel = _onCancel;

        Dismiss();
        cancel?.Invoke(id);
    }

    /// <summary><c>DialogBox.uc OnProgressTimeUp</c>: the minibar ran out and the dialog cancels itself.</summary>
    private void HandleTimeout()
    {
        if (!InUse || _gate.Style != (int)DialogBoxStyle.Progress)
            return;

        HandleCancel();
    }

    private void Dismiss()
    {
        HideTextEditField();
        StopCountdown();
        _gate.End();
        _onOk = null;
        _onCancel = null;
        _onCount = null;
        UnregisterOpenedWindow();
        base.HideWindow();
    }

    private bool _registeredOpened;

    /// <summary>Puts the open modal on the Escape stack so Escape answers it with Cancel.</summary>
    private void RegisterOpenedWindow()
    {
        if (_registeredOpened)
            return;
        L2GameUI ui = SystemUIPacketServices.Ui;
        if (ui == null)
            return;
        ui.WindowOpened(this);
        _registeredOpened = true;
    }

    private void UnregisterOpenedWindow()
    {
        if (!_registeredOpened)
            return;
        _registeredOpened = false;
        SystemUIPacketServices.Ui?.WindowClosed(this);
    }

    private string CurrentEditText()
    {
        if (_gate.Style == (int)DialogBoxStyle.NumberPad)
            return _editValue.ToString();
        if (_gate.Style == (int)DialogBoxStyle.Text && _textEditField != null)
            return _textEditField.value ?? "";
        return "";
    }

    private static int ParseCount(string text) =>
        int.TryParse(text, out int value) ? value : 0;

    private void StartCountdown(int milliseconds)
    {
        StopCountdown();

        if (milliseconds <= 0)
        {
            throw new InterludeDataMissingException(
                "dialog parameter", "DialogSetParamInt", "DialogBox style 7",
                "Style 7 needs a timeout in DialogSetParamInt; the caller passed " + milliseconds + " ms.");
        }

        _totalSeconds = milliseconds / 1000f;
        _remainingSeconds = _totalSeconds;
        ResetProgress();
        _countdown = StartCoroutine(RunCountdown());
    }

    private IEnumerator RunCountdown()
    {
        while (_remainingSeconds > 0f)
        {
            _remainingSeconds -= Time.unscaledDeltaTime;
            SetProgress(_remainingSeconds / _totalSeconds);
            yield return null;
        }

        _countdown = null;
        HandleTimeout();
    }

    private void StopCountdown()
    {
        if (_countdown == null)
            return;

        StopCoroutine(_countdown);
        _countdown = null;
    }

    private void ResetProgress()
    {
        SetProgress(1f);
    }

    private void SetProgress(float ratio)
    {
        if (_progressFill == null)
            return;

        _progressFill.style.width = Length.Percent(Mathf.Clamp01(ratio) * 100f);
    }

    /// <summary>
    /// <c>DialogBox.uc HideDialog</c> (<c>UICommonAPI.DialogHide</c>, called by <c>SystemMenuWnd.uc</c> before
    /// its Restart / Exit question): closes the open question without answering it. Unlike
    /// <see cref="HideWindow"/> no Cancel callback runs, so the replaced request is neither accepted nor declined.
    /// </summary>
    public void HideDialog()
    {
        if (!InUse)
            return;

        Dismiss();
    }

    /// <summary><c>UIAPI_PROGRESSCTRL.Stop</c> from <c>DialogBox.uc OnHide</c>.</summary>
    /// <summary>
    /// An external close (Escape closes the topmost entry of <c>L2GameUI._openedWindows</c>) while a question
    /// is open is the Cancel answer: the caller gets its cancel callback (trade / party decline) instead of a
    /// dialog that silently vanished with the request still pending.
    /// </summary>
    public override void HideWindow()
    {
        if (InUse)
        {
            HandleCancel();
            return;
        }

        StopCountdown();
        _gate.End();
        UnregisterOpenedWindow();
        base.HideWindow();
    }
}
