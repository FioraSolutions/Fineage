using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    /// <summary>
    /// <c>DialogBox.uc OnLoad</c> runs once per process: the modal is a single element reused by every
    /// caller, exactly like the original (a second <c>ShowDialog</c> while one is up logs "DialogBox in Use").
    /// </summary>
    public bool InUse { get; private set; }

    /// <summary><c>DialogSetID</c> — identifies the request the answer belongs to.</summary>
    public void SetId(int id) => _id = id;

    /// <summary><c>DialogSetParamInt</c> — style 7 timeout, style 6 "all" count.</summary>
    public void SetParamInt(int param) => _paramInt = param;

    /// <summary><c>DialogSetReservedInt</c> — the object the answer applies to (trade item / requestor).</summary>
    public void SetReservedInt(int value) => _reservedInt = value;

    /// <summary>
    /// <c>DialogShow(Style, Message)</c>. <paramref name="message"/> is the fully substituted sysstring;
    /// callers use <see cref="FormatSystemMessage"/> so the <c>$s1</c> placeholders are never shown.
    /// </summary>
    public void ShowDialog(DialogBoxStyle style, string message)
    {
        if (InUse)
        {
            Debug.LogError(
                "[DialogBox] ShowDialog while id " + _id + " (" + _style + ") is still open — the original "
                + "logs 'DialogBox in Use' and refuses the second dialog. Raise it after the first answers.");
            return;
        }

        if (_windowEle == null)
        {
            Debug.LogError("[DialogBox] cannot show style " + style + ": the window was never built.");
            return;
        }

        _style = style;
        SetStyle(style);
        ApplyMessage(message);

        base.ShowWindow();
        _windowEle.BringToFront();
        InUse = true;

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

        float width = _body != null ? _body.resolvedStyle.width : 0f;
        if (width <= 0f)
            width = 306f;

        switch (style)
        {
            case DialogBoxStyle.Confirm:
            case DialogBoxStyle.Text:
            case DialogBoxStyle.ConfirmText:
            case DialogBoxStyle.Progress:
                ShowControl(_okButton);
                ShowControl(_cancelButton);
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
                break;
        }

        if (style == DialogBoxStyle.Progress)
            ShowControl(_progress);

        // DialogBox.uc SetWindowSize("DialogBox", bodyRect.nWidth(, + numpadRect.nWidth for style 6), height).
        // Root textures are cropped from the top-left, so narrowing the root keeps the body art intact.
        float rootWidth = style == DialogBoxStyle.NumberPad ? width + NumberPadWidth : width;
        if (_windowEle != null)
            _windowEle.style.width = rootWidth;
    }

    private const float NumberPadWidth = 128f;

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

        int id = _id;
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

        int id = _id;
        Action<int> cancel = _onCancel;

        Dismiss();
        cancel?.Invoke(id);
    }

    /// <summary><c>DialogBox.uc OnProgressTimeUp</c>: the minibar ran out and the dialog cancels itself.</summary>
    private void HandleTimeout()
    {
        if (!InUse || _style != DialogBoxStyle.Progress)
            return;

        HandleCancel();
    }

    private void Dismiss()
    {
        StopCountdown();
        InUse = false;
        _onOk = null;
        _onCancel = null;
        _onCount = null;
        base.HideWindow();
    }

    private string CurrentEditText()
    {
        // Style 6 keeps its digits in the number pad buffer; every other style has no editable answer.
        return _style == DialogBoxStyle.NumberPad ? _editValue.ToString() : "";
    }

    private static int ParseCount(string text) =>
        int.TryParse(text, out int value) ? value : 0;

    private void StartCountdown(int milliseconds)
    {
        StopCountdown();

        if (milliseconds <= 0)
        {
            Debug.LogError(
                "[DialogBox] style 7 needs a timeout in DialogSetParamInt; the caller passed " + milliseconds
                + " ms.");
            ResetProgress();
            return;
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

    /// <summary><c>UIAPI_PROGRESSCTRL.Stop</c> from <c>DialogBox.uc OnHide</c>.</summary>
    public override void HideWindow()
    {
        StopCountdown();
        InUse = false;
        base.HideWindow();
    }
}
