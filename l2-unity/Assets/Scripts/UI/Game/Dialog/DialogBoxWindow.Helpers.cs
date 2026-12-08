using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    private const int SysMsgDialogOk = 1337;
    private const int SysMsgDialogCancel = 1342;

    private VisualElement _body;
    private Label _text;
    private Label _readingText;
    private VisualElement _progress;
    private VisualElement _progressFill;
    private Button _okButton;
    private Button _cancelButton;
    private Button _centerOkButton;

    private DialogBoxStyle _style = DialogBoxStyle.Confirm;
    private int _id;
    private int _paramInt;
    private int _reservedInt;
    private Action<int, string> _onOk;
    private Action<int> _onCancel;
    private Action<int, int> _onCount;
    private Coroutine _countdown;
    private float _remainingSeconds;
    private float _totalSeconds;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DialogBoxPacketServices.Bind(this);
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    protected override void LoadAssets()
    {
        // DialogBox is authored entirely in interface.xdat; the UXML is an empty host.
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/DialogBox");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
        OnCenterScreen(root);
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        if (!InterludeWindowLayout.Apply(_windowEle, LayoutName))
        {
            Debug.LogError(
                "[DialogBox] Interlude window '" + LayoutName + "' is not in WindowLayouts.json — no modal "
                + "can be shown.");
            return;
        }

        var dragArea = GetElementByClass("drag-area");
        if (dragArea != null)
            dragArea.AddManipulator(new DragManipulator(dragArea, _windowEle));
        RegisterClickWindowEvent(_windowEle, dragArea);

        _body = GetElementById("DialogBody");
        _text = GetElementById("DialogText") as Label;
        _readingText = GetElementById("DialogReadingText") as Label;
        _progress = GetElementById("DialogProgress");
        _okButton = GetElementById("OKButton") as Button;
        _cancelButton = GetElementById("CancelButton") as Button;
        _centerOkButton = GetElementById("CenterOKButton") as Button;

        if (_body == null || _text == null)
        {
            Debug.LogError(
                "[DialogBox] DialogBody/DialogText missing after the layout pass — every dialog would be blank.");
            return;
        }

        // DialogText / DialogReadingText are TextBoxes: the xdat leaves their texture empty, so any glyph
        // art inherited from a previous control would be stretched across the message area.
        _text.style.backgroundImage = StyleKeyword.None;
        if (_readingText != null)
            _readingText.style.backgroundImage = StyleKeyword.None;

        _progressFill = _progress != null ? _progress.Q<VisualElement>("DialogProgress__fill") : null;
        if (_progress == null)
            Debug.LogError("[DialogBox] DialogProgress missing after the layout pass — style 7 cannot run.");

        WireButton(_okButton, "OKButton", HandleOk);
        WireButton(_cancelButton, "CancelButton", HandleCancel);
        WireButton(_centerOkButton, "CenterOKButton", HandleOk);

        ApplyButtonLabels();
    }

    private static void WireButton(Button button, string controlName, Action onClick)
    {
        if (button == null)
        {
            Debug.LogError("[DialogBox] " + controlName + " is missing after the layout pass.");
            return;
        }

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.clicked += onClick;
    }

    /// <summary>
    /// <c>DialogBox.uc OnLoad</c>: <c>SetButtonName(1337, 1342)</c> — the Interlude face carries no text,
    /// NCCalculate paints the sysstring over <c>btn1_normal</c>.
    /// </summary>
    private void ApplyButtonLabels()
    {
        SystemMessageTable table = TablePacketServices.SystemMessages;
        if (table == null)
        {
            Debug.LogError("[DialogBox] SystemMessageTable is missing — OK / Cancel stay unlabelled.");
            return;
        }

        SetButtonLabel(_okButton, table.GetSystemMessage(SysMsgDialogOk));
        SetButtonLabel(_centerOkButton, table.GetSystemMessage(SysMsgDialogOk));
        SetButtonLabel(_cancelButton, table.GetSystemMessage(SysMsgDialogCancel));
    }

    private static void SetButtonLabel(Button button, SystemMessageDat message)
    {
        if (button == null)
            return;

        string text = message != null ? message.Message : "";
        if (string.IsNullOrEmpty(text))
        {
            Debug.LogError("[DialogBox] dialog button sysstring is missing from the message table.");
            return;
        }

        Label label = button.Q<Label>("ButtonLabel");
        if (label == null)
        {
            label = new Label { name = "ButtonLabel" };
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.top = 0f;
            label.style.right = 0f;
            label.style.bottom = 0f;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.Add(label);
        }

        label.text = text;
    }
}
