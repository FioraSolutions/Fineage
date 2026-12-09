using System;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    /// <summary>Digits typed on the number pad (style 6), mirrored into DialogBox.DialogBoxEdit.</summary>
    private readonly StringBuilder _editValue = new StringBuilder();

    /// <summary>
    /// Style 6 (<c>DIALOG_NumberPad</c>): "How many of your X(s) do you wish to move?" (sysstring 72) over
    /// the 128×128 Calculate1 pad. The ok answer is the count; <c>numAll</c> fills the stack size.
    /// </summary>
    public bool ShowNumberPad(
        int id,
        int maxCount,
        string message,
        Action<int, int> onCount,
        Action<int> onCancel)
    {
        if (!CanShow("ShowNumberPad id " + id))
            return false;

        _onOk = null;
        _onCount = onCount;
        _onCancel = onCancel;
        SetId(id);
        SetParamInt(maxCount);

        _editValue.Clear();
        ShowDialog(DialogBoxStyle.NumberPad, message);

        if (_editValue.Length == 0)
            SetEditValue(maxCount.ToString());

        WireNumberPad();
        // CanShow passed, so ShowDialog claimed the gate: the count question is on screen.
        return true;
    }

    /// <summary><c>DialogBox.uc OnClickButton</c> number pad cases → <c>HandleNumberClick</c>.</summary>
    private void WireNumberPad()
    {
        for (int i = 0; i <= 9; i++)
        {
            string name = "num" + i;
            Button button = GetElementById(name) as Button;
            if (button == null)
            {
                throw new InterludeDataMissingException(
                    "control", name, "DialogBox layout",
                    "The number pad is incomplete, so style 6 cannot be answered.");
            }

            if (button.userData as string == NumberPadWired)
                continue;
            button.userData = NumberPadWired;

            int digit = i;
            button.clicked += () => AppendDigit(digit);
        }

        WireNumberPadButton("numAll", () => SetEditValue(_paramInt.ToString()));
        WireNumberPadButton("numBS", Backspace);
        WireNumberPadButton("numC", () => SetEditValue("0"));
    }

    private const string NumberPadWired = "numpad-wired";

    private void WireNumberPadButton(string name, Action onClick)
    {
        Button button = GetElementById(name) as Button;
        if (button == null)
        {
            throw new InterludeDataMissingException(
                "control", name, "DialogBox layout",
                "The number pad is incomplete, so style 6 cannot be answered.");
        }

        if (button.userData as string == NumberPadWired)
            return;
        button.userData = NumberPadWired;
        button.clicked += onClick;
    }

    private void AppendDigit(int digit)
    {
        if (_editValue.Length >= 10)
            return;

        if (_editValue.Length == 1 && _editValue[0] == '0')
            _editValue.Clear();

        _editValue.Append(digit);
        ClampEditValue();
        RenderEditValue();
    }

    private void Backspace()
    {
        if (_editValue.Length == 0)
        {
            SetEditValue("0");
            return;
        }

        _editValue.Length -= 1;
        if (_editValue.Length == 0)
            _editValue.Append('0');
        RenderEditValue();
    }

    private void SetEditValue(string text)
    {
        _editValue.Clear();
        _editValue.Append(text ?? "");
        ClampEditValue();
        RenderEditValue();
    }

    /// <summary>The answer can never exceed the stack the caller offered (DialogSetParamInt).</summary>
    private void ClampEditValue()
    {
        if (_paramInt <= 0)
            return;

        if (!int.TryParse(_editValue.ToString(), out int value))
            return;

        if (value > _paramInt)
        {
            _editValue.Clear();
            _editValue.Append(_paramInt);
        }
    }

    private void RenderEditValue()
    {
        if (_countLabel == null)
        {
            VisualElement edit = GetElementById("DialogBoxEdit");
            if (edit == null)
            {
                throw new InterludeDataMissingException(
                    "control", "DialogBoxEdit", "DialogBox layout",
                    "The number pad has nowhere to print the typed count.");
            }

            float height = edit.resolvedStyle.height > 0f ? edit.resolvedStyle.height : 17f;
            _countLabel = new Label { name = "DialogBoxEditText" };
            _countLabel.pickingMode = PickingMode.Ignore;
            _countLabel.style.position = Position.Absolute;
            _countLabel.style.right = 3f;
            _countLabel.style.top = 0f;
            _countLabel.style.height = height;
            _countLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            _countLabel.style.color = Color.white;
            edit.Add(_countLabel);
        }

        _countLabel.text = _editValue.ToString();
    }

    private Label _countLabel;
}
