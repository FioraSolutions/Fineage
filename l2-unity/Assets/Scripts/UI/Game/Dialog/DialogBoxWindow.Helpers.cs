using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class DialogBoxWindow : L2PopupWindow
{
    private VisualElement _body;
    private Label _text;
    private Label _readingText;
    private VisualElement _progress;
    private VisualElement _progressFill;
    private Button _okButton;
    private Button _cancelButton;
    private Button _centerOkButton;
    private VisualElement _numberPad;

    // DialogSetID / DialogSetParamInt write the request the caller is about to raise; ShowDialog hands them to
    // InterludeModalGate, and from then on the gate is the only holder of the id and style (a second copy in
    // this window drifted from it every time the dialog ended without the caller noticing).
    private int _pendingId;
    private int _paramInt;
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
        // Placement comes from the extracted wndDefPos (CENTER) through InterludeWindowLayout.Apply; the
        // style-specific anchor (style 7 sits on BottomCenter) is applied by SetStyle→ApplyAnchor when a caller
        // actually shows a question. Anchoring here would need a style the modal does not have yet.
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        if (!InterludeWindowLayout.Apply(_windowEle, LayoutName))
        {
            throw new InterludeDataMissingException(
                "window layout", LayoutName, "Resources/Data/UI/Interlude/WindowLayouts.json",
                "No modal can be shown without the extracted DialogBox tree.");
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
        _numberPad = GetElementById("NumberPad");

        if (_body == null || _text == null)
        {
            throw new InterludeDataMissingException(
                "control", "DialogBody/DialogText", "DialogBox layout",
                "Every dialog would be blank without the message box.");
        }

        // DialogText / DialogReadingText are TextBoxes: the xdat leaves their texture empty, so any glyph
        // art inherited from a previous control would be stretched across the message area.
        _text.style.backgroundImage = StyleKeyword.None;
        if (_readingText != null)
            _readingText.style.backgroundImage = StyleKeyword.None;

        _progressFill = _progress != null ? _progress.Q<VisualElement>("DialogProgress__fill") : null;
        if (_progress == null)
        {
            throw new InterludeDataMissingException(
                "control", "DialogProgress", "DialogBox layout",
                "Style 7 (the trade and party question) cannot run without its minibar.");
        }

        WireButton(_okButton, "OKButton", HandleOk);
        WireButton(_cancelButton, "CancelButton", HandleCancel);
        WireButton(_centerOkButton, "CenterOKButton", HandleOk);

        ApplyButtonLabels();
    }

    private static void WireButton(Button button, string controlName, Action onClick)
    {
        if (button == null)
        {
            throw new InterludeDataMissingException(
                "control", controlName, "DialogBox layout",
                "The button is missing after the layout pass, so its style can never be answered.");
        }

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.clicked += onClick;
    }

    /// <summary>
    /// <c>DialogBox.uc OnLoad</c>: <c>SetButtonName(1337, 1342)</c> — the Interlude face carries no text,
    /// NCCalculate paints the sysstring over <c>btn1_normal</c>. 1337 / 1342 are sysstrings, not system
    /// messages; see <see cref="InterludeButtonLabel"/>.
    /// </summary>
    private void ApplyButtonLabels()
    {
        InterludeButtonLabel.Apply(_okButton, InterludeButtonLabel.SysStringOk, "DialogBox");
        InterludeButtonLabel.Apply(_centerOkButton, InterludeButtonLabel.SysStringOk, "DialogBox");
        InterludeButtonLabel.Apply(_cancelButton, InterludeButtonLabel.SysStringCancel, "DialogBox");
    }
}
