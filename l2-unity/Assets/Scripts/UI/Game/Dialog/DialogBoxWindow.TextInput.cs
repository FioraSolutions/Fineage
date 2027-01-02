using System;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    TextField _textEditField;
    bool _defaultOkOnEnter;
    int _textEditMaxLength = -1;

    /// <summary>
    /// Style 2 (<c>DialogShow(2, …)</c>): OK + Cancel + read/write text box. Used by private-store and recipe-shop message entry.
    /// </summary>
    public bool ShowTextEdit(
        int id,
        string message,
        string initialText,
        int maxLength,
        bool defaultOkOnEnter,
        Action<int, string> onOk,
        Action<int> onCancel)
    {
        if (!CanShow("ShowTextEdit id " + id))
            return false;

        _onOk = onOk;
        _onCancel = onCancel;
        _onCount = null;
        _defaultOkOnEnter = defaultOkOnEnter;
        _textEditMaxLength = maxLength > 0 ? maxLength : -1;
        SetId(id);

        ShowDialog(DialogBoxStyle.Text, message);
        EnsureTextEditField();
        _textEditField.SetValueWithoutNotify(initialText ?? "");
        _textEditField.Focus();
        return true;
    }

    void EnsureTextEditField()
    {
        if (_edit == null)
            return;

        if (_textEditField == null)
        {
            _textEditField = new TextField { name = "DialogBoxTextInput" };
            _textEditField.AddToClassList("il-native-dialog-text-input");
            _textEditField.RegisterValueChangedCallback(OnTextEditChanged);
            _edit.Add(_textEditField);
        }

        _textEditField.style.display = DisplayStyle.Flex;
        if (_textEditMaxLength > 0)
            _textEditField.maxLength = _textEditMaxLength;

        Label padLabel = _edit.Q<Label>("DialogBoxEditText");
        if (padLabel != null)
            padLabel.style.display = DisplayStyle.None;
    }

    void OnTextEditChanged(ChangeEvent<string> evt)
    {
        if (_textEditMaxLength <= 0 || _textEditField == null)
            return;
        string v = evt.newValue ?? "";
        if (v.Length > _textEditMaxLength)
            _textEditField.SetValueWithoutNotify(v.Substring(0, _textEditMaxLength));
    }

    void HideTextEditField()
    {
        if (_textEditField != null)
            _textEditField.style.display = DisplayStyle.None;
        if (_edit != null)
        {
            Label padLabel = _edit.Q<Label>("DialogBoxEditText");
            if (padLabel != null)
                padLabel.style.display = DisplayStyle.None;
        }
        _defaultOkOnEnter = false;
        _textEditMaxLength = -1;
    }
}