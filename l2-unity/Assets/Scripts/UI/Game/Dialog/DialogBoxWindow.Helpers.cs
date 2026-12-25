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

    private VisualElement _container;
    private VisualElement _edit;

    protected override void LoadAssets()
    {
        // Native flex layout authored in DialogBox.uxml (fullscreen picking-Ignore host + DialogBox panel).
        _windowTemplate = LoadAsset("Data/UI/_Elements/Game/DialogBox");
    }

    protected override IEnumerator BuildWindow(VisualElement root)
    {
        InitWindow(root);
        yield return new WaitForEndOfFrame();
    }

    protected override void InitWindow(VisualElement root)
    {
        base.InitWindow(root);

        // L2Window clones the UXML root, which is the fullscreen host. The window element every L2Window
        // call shows, hides and hit-tests must be the DialogBox panel itself, so the host stays a pure
        // positioning layer that never blocks clicks outside the panel.
        _container = _windowEle;
        if (_container == null || _container.name != ContainerName)
        {
            throw new InterludeDataMissingException(
                "window", ContainerName, "Resources/Data/UI/_Elements/Game/DialogBox.uxml",
                "The native DialogBox host is missing, so the modal has nowhere to be anchored.");
        }

        VisualElement panel = _container.Q<VisualElement>(LayoutName);
        if (panel == null)
        {
            throw new InterludeDataMissingException(
                "window", LayoutName, "Resources/Data/UI/_Elements/Game/DialogBox.uxml",
                "No modal can be shown without the native DialogBox panel.");
        }

        _container.pickingMode = PickingMode.Ignore;
        _container.style.display = DisplayStyle.Flex;
        _windowEle = panel;
        panel.style.display = _isWindowHidden ? DisplayStyle.None : DisplayStyle.Flex;

        RegisterClickWindowEvent(_windowEle, null);

        _body = GetElementById("DialogBody");
        _text = GetElementById("DialogText") as Label;
        _readingText = GetElementById("DialogReadingText") as Label;
        _edit = GetElementById("DialogBoxEdit");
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

        if (_edit == null)
        {
            throw new InterludeDataMissingException(
                "control", "DialogBoxEdit", "DialogBox layout",
                "The number pad has nowhere to print the typed count.");
        }

        _progressFill = _progress != null ? _progress.Q<VisualElement>("DialogProgress__fill") : null;
        if (_progress == null || _progressFill == null)
        {
            throw new InterludeDataMissingException(
                "control", "DialogProgress", "DialogBox layout",
                "Style 7 (the trade and party question) cannot run without its minibar.");
        }

        if (_numberPad == null)
        {
            throw new InterludeDataMissingException(
                "control", "NumberPad", "DialogBox layout",
                "Style 6 cannot be answered without the number pad.");
        }

        InterludeButtonLabel.Wire(_okButton, "OKButton", "DialogBox", HandleOk);
        InterludeButtonLabel.Wire(_cancelButton, "CancelButton", "DialogBox", HandleCancel);
        InterludeButtonLabel.Wire(_centerOkButton, "CenterOKButton", "DialogBox", HandleOk);

        RegisterKeyboard();
        ApplyButtonLabels();
    }

    public const string ContainerName = "DialogBoxRoot";

    /// <summary>The fullscreen flex host that positions the panel; exposed for layout tests.</summary>
    public VisualElement ContainerElement => _container;


    /// <summary>
    /// <c>DialogBox.uc OnLoad</c>: <c>SetButtonName(1337, 1342)</c> — the Interlude face carries no text,
    /// NCCalculate paints the sysstring over <c>btn1_normal</c>. 1337 / 1342 are sysstrings, not system
    /// messages. They are read from the Interlude sysstring table (1337 = "Confirm", 1342 = "Cancel");
    /// the later Classic table renames 1337 to "OK".
    /// </summary>
    private void ApplyButtonLabels()
    {
        ApplyInterludeLabel(_okButton, InterludeButtonLabel.SysStringOk);
        ApplyInterludeLabel(_centerOkButton, InterludeButtonLabel.SysStringOk);
        ApplyInterludeLabel(_cancelButton, InterludeButtonLabel.SysStringCancel);
    }

    /// <summary>Paints an Interlude sysstring over the child <c>ButtonLabel</c> of a native <c>.il-native-btn-sm</c>.</summary>
    /// <exception cref="InterludeDataMissingException">
    /// The button, its caption or the Interlude sysstring is missing: a button whose face cannot be labelled
    /// leaves the player unable to tell Confirm from Cancel.
    /// </exception>
    private static void ApplyInterludeLabel(Button button, int sysstringId)
    {
        if (button == null)
        {
            throw new InterludeDataMissingException(
                "control", "button", "DialogBox",
                "The window did not resolve the button that carries sysstring " + sysstringId + ".");
        }

        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            throw new InterludeDataMissingException(
                "sysstring table", SysStringTable.InterludeSysStringRelativePath,
                SysStringTable.InterludeSysStringRelativePath,
                "[DialogBox] TablePacketServices.SysStrings is not bound; sysstring " + sysstringId + " cannot be painted.");
        }

        string text = table.GetInterlude(sysstringId);
        if (string.IsNullOrEmpty(text))
        {
            throw new InterludeDataMissingException(
                "sysstring", sysstringId.ToString(), SysStringTable.InterludeSysStringRelativePath,
                "[DialogBox] the button face would stay blank.");
        }

        Label label = button.Q<Label>("ButtonLabel");
        if (label == null)
        {
            throw new InterludeDataMissingException(
                "control", "ButtonLabel", "DialogBox." + button.name,
                "The native button has no caption label for sysstring " + sysstringId + ".");
        }

        label.text = text;
    }
}
