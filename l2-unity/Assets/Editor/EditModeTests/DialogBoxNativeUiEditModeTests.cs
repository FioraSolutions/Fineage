using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Native flex DialogBox (interface.xdat): loads the real DialogBox.uxml and pins the retail geometry,
/// the Interlude Confirm / Cancel captions, style 4, DialogBoxEdit visibility and the Enter / Escape answers.
/// </summary>
public sealed class DialogBoxNativeUiEditModeTests
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    GameObject _go;
    VisualElement _root;
    DialogBoxWindow _dialog;
    int _cancelCount;
    int _okCount;
    int _lastCancelId;

    [SetUp]
    public void SetUp()
    {
        SysStringTable table = TablePacketServices.SysStrings;
        if (table != null)
            table.Initialize();

        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/DialogBox");
        Assert.IsNotNull(uxml, "DialogBox.uxml must load");

        _root = new VisualElement { name = "TestHudRoot" };
        _go = new GameObject("DialogBoxNativeUiTestHost");
        _dialog = _go.AddComponent<DialogBoxWindow>();

        SetField("_windowTemplate", uxml);
        MethodInfo init = typeof(DialogBoxWindow).GetMethod("InitWindow", Any);
        Assert.IsNotNull(init, "DialogBoxWindow.InitWindow");
        init.Invoke(_dialog, new object[] { _root });
        _dialog.HideWindow();

        _cancelCount = 0;
        _okCount = 0;
        _lastCancelId = -1;
    }

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    [Test]
    public void Uxml_authors_native_tree_without_legacy_layout()
    {
        string uxml = System.IO.File.ReadAllText(
            System.IO.Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/Game/DialogBox.uxml"));
        StringAssert.Contains("L2StyleSheet.uss", uxml);
        StringAssert.Contains("il-native-dialog-root", uxml);

        string lifecycle = System.IO.File.ReadAllText(
            System.IO.Path.Combine(Application.dataPath, "Scripts/UI/Game/Dialog/DialogBoxWindow.Lifecycle.cs"));
        string helpers = System.IO.File.ReadAllText(
            System.IO.Path.Combine(Application.dataPath, "Scripts/UI/Game/Dialog/DialogBoxWindow.Helpers.cs"));
        StringAssert.DoesNotContain("InterludeWindowLayout", lifecycle);
        StringAssert.DoesNotContain("InterludeWindowLayout", helpers);
        StringAssert.Contains("table.Get(sysstringId)", helpers);
    }

    [Test]
    public void Window_element_is_the_panel_and_fullscreen_host_ignores_picking()
    {
        VisualElement windowEle = (VisualElement)GetField("_windowEle");
        Assert.AreEqual("DialogBox", windowEle.name, "_windowEle must be the DialogBox panel");

        VisualElement host = _dialog.ContainerElement;
        Assert.IsNotNull(host, "DialogBoxRoot host");
        Assert.AreEqual(DialogBoxWindow.ContainerName, host.name);
        Assert.AreSame(host, windowEle.parent, "panel sits inside the fullscreen host");
        Assert.AreSame(_root, host.parent, "host is attached to the HUD root");
        Assert.AreEqual(PickingMode.Ignore, host.pickingMode, "clicks outside the panel must pass through");
        Assert.IsTrue(host.ClassListContains("il-native-dialog-root"));
    }

    [Test]
    public void Panel_is_306x128_and_434x128_with_number_pad()
    {
        string uss = ReadUss();
        StringAssert.Contains(".il-native-dialog {", uss);
        string panel = RuleBody(uss, ".il-native-dialog {");
        StringAssert.Contains("width: 306px;", panel);
        StringAssert.Contains("height: 128px;", panel);
        StringAssert.Contains("overflow: hidden;", panel);

        string wide = RuleBody(uss, ".il-native-dialog-wide {");
        StringAssert.Contains("width: 434px;", wide);

        string back = RuleBody(uss, ".il-native-dialog-back {");
        StringAssert.Contains("width: 512px;", back);
        StringAssert.Contains("height: 128px;", back);
        StringAssert.Contains("Dialog_Interlude_calculate12_back", back);

        Texture2D plate = Resources.Load<Texture2D>("Data/UI/Dialog/Interlude/Dialog_Interlude_calculate12_back");
        Assert.IsNotNull(plate);
        Assert.AreEqual(512, plate.width);
        Assert.AreEqual(128, plate.height);

        VisualElement panelEle = Panel();
        Assert.IsTrue(_dialog.ShowConfirmText(40, "Restart?", OnOk, OnCancel));
        Assert.IsFalse(panelEle.ClassListContains("il-native-dialog-wide"), "style 4 is the narrow 306 px panel");
        _dialog.HideWindow();

        Assert.IsTrue(_dialog.ShowNumberPad(41, 10, "How many?", (id, count) => { }, OnCancel));
        Assert.IsTrue(panelEle.ClassListContains("il-native-dialog-wide"), "style 6 widens the panel to 434 px");
    }

    [Test]
    public void Buttons_are_76x23_btn1_faces_with_interlude_confirm_cancel_labels()
    {
        string uss = ReadUss();
        string btn = RuleBody(uss, ".il-native-btn-sm {");
        StringAssert.Contains("width: 76px;", btn);
        StringAssert.Contains("height: 23px;", btn);
        StringAssert.Contains("btn1_normal", btn);
        StringAssert.Contains("background-size: 128px 32px;", btn);
        StringAssert.Contains("btn1_normalon", RuleBody(uss, ".il-native-btn-sm:active {"));
        StringAssert.DoesNotContain(".il-native-btn-sm:hover", uss, "btn1 has no hover face");

        StringAssert.Contains("left: 75px;", RuleBody(uss, ".il-native-dialog #OKButton {"));
        StringAssert.Contains("left: 155px;", RuleBody(uss, ".il-native-dialog #CancelButton {"));
        StringAssert.Contains("left: 115px;", RuleBody(uss, ".il-native-dialog #CenterOKButton {"));

        VisualElement panel = Panel();
        Assert.AreEqual("Confirm", panel.Q<Button>("OKButton").Q<Label>("ButtonLabel").text);
        Assert.AreEqual("Confirm", panel.Q<Button>("CenterOKButton").Q<Label>("ButtonLabel").text);
        Assert.AreEqual("Cancel", panel.Q<Button>("CancelButton").Q<Label>("ButtonLabel").text);
    }

    [Test]
    public void Body_controls_match_retail_rects_in_uss()
    {
        string uss = ReadUss();
        string text = RuleBody(uss, ".il-native-dialog-text {");
        StringAssert.Contains("left: 41px;", text);
        StringAssert.Contains("top: 9px;", text);
        StringAssert.Contains("width: 258px;", text);
        StringAssert.Contains("height: 50px;", text);
        StringAssert.Contains("rgb(220, 220, 220)", text);

        string reading = RuleBody(uss, ".il-native-dialog-reading {");
        StringAssert.Contains("top: 57px;", reading);
        StringAssert.Contains("rgb(228, 202, 127)", reading);

        string edit = RuleBody(uss, ".il-native-dialog-edit {");
        StringAssert.Contains("left: 75px;", edit);
        StringAssert.Contains("top: 73px;", edit);
        StringAssert.Contains("width: 156px;", edit);
        StringAssert.Contains("height: 17px;", edit);

        string progress = RuleBody(uss, ".il-native-dialog-progress {");
        StringAssert.Contains("left: 42px;", progress);
        StringAssert.Contains("top: 61px;", progress);
        StringAssert.Contains("width: 222px;", progress);
        StringAssert.Contains("height: 6px;", progress);
        StringAssert.Contains("minibar_back", progress);
        StringAssert.Contains("minibar_time1", RuleBody(uss, ".il-native-dialog-progress-fill {"));

        StringAssert.Contains("justify-content: flex-end;", RuleBody(uss, ".il-native-dialog-root-bottom {"));
        string host = RuleBody(uss, ".il-native-dialog-root {");
        StringAssert.Contains("align-items: center;", host);
        StringAssert.Contains("justify-content: center;", host);
    }

    [Test]
    public void Style4_confirm_text_shows_ok_cancel_without_timer_numpad_or_edit()
    {
        VisualElement panel = Panel();
        Assert.IsTrue(_dialog.ShowConfirmText(7, "Are you sure you want to exit the game?", OnOk, OnCancel));
        Assert.IsTrue(_dialog.IsShowing(7));
        Assert.IsTrue(IsShown(panel.Q("OKButton")));
        Assert.IsTrue(IsShown(panel.Q("CancelButton")));
        Assert.IsFalse(IsShown(panel.Q("CenterOKButton")));
        Assert.IsFalse(IsShown(panel.Q("DialogProgress")), "style 4 has no timer");
        Assert.IsFalse(IsShown(panel.Q("NumberPad")), "style 4 has no number pad");
        Assert.IsFalse(IsShown(panel.Q("DialogBoxEdit")), "DialogBoxEdit is style 6 only");
        Assert.IsFalse(_dialog.ContainerElement.ClassListContains("il-native-dialog-root-bottom"), "style 4 is centred");
        Assert.AreEqual("Are you sure you want to exit the game?", panel.Q<Label>("DialogText").text);

        Assert.IsFalse(_dialog.ShowConfirmText(8, "second", OnOk, OnCancel), "DialogBox in Use refuses a second question");
    }

    [Test]
    public void DialogBoxEdit_is_visible_only_in_style6()
    {
        VisualElement panel = Panel();
        VisualElement edit = panel.Q("DialogBoxEdit");

        Assert.IsTrue(_dialog.ShowAlert(DialogBoxStyle.Alert, "alert", OnOk));
        Assert.IsFalse(IsShown(edit), "style 1");
        Assert.IsTrue(IsShown(panel.Q("CenterOKButton")));
        _dialog.HideWindow();

        Assert.IsTrue(_dialog.ShowConfirmText(1, "confirm", OnOk, OnCancel));
        Assert.IsFalse(IsShown(edit), "style 4");
        _dialog.HideWindow();

        Assert.IsTrue(_dialog.ShowNumberPad(2, 25, "count", (id, count) => { }, OnCancel));
        Assert.IsTrue(IsShown(edit), "style 6 shows DialogBoxEdit");
        Assert.IsTrue(IsShown(panel.Q("NumberPad")));
        Assert.AreEqual("25", edit.Q<Label>("DialogBoxEditText").text, "style 6 starts with the stack size");
        _dialog.HideWindow();
        Assert.IsFalse(_dialog.InUse);
    }

    [Test]
    public void Style7_anchors_panel_to_bottom_center()
    {
        _dialog.SetId(DialogBoxIds.TradeRequest);
        _dialog.SetParamInt(10000);
        _dialog.ShowDialog(DialogBoxStyle.Progress, "trade?");
        Assert.IsTrue(_dialog.InUse);
        Assert.IsTrue(_dialog.ContainerElement.ClassListContains("il-native-dialog-root-bottom"));
        Assert.IsTrue(IsShown(Panel().Q("DialogProgress")));
        _dialog.HideWindow();
        Assert.IsFalse(_dialog.ContainerElement.ClassListContains("il-native-dialog-root-bottom") && _dialog.InUse);
    }

    [Test]
    public void Enter_answers_cancel_like_dialogbox_default_action()
    {
        Assert.IsTrue(_dialog.ShowConfirmText(11, "confirm", OnOk, OnCancel));
        Assert.IsTrue(_dialog.HandleDialogKey(KeyCode.Return));
        Assert.AreEqual(1, _cancelCount, "Enter runs DoDefaultAction = Cancel (EDefaultNone)");
        Assert.AreEqual(11, _lastCancelId);
        Assert.AreEqual(0, _okCount);
        Assert.IsFalse(_dialog.InUse);

        Assert.IsFalse(_dialog.HandleDialogKey(KeyCode.Return), "closed dialog ignores keys");

        Assert.IsTrue(_dialog.ShowNumberPad(12, 5, "count", (id, count) => _okCount++, OnCancel));
        Assert.IsTrue(_dialog.HandleDialogKey(KeyCode.KeypadEnter));
        Assert.AreEqual(2, _cancelCount, "style 6 Enter cancels instead of submitting the count");
        Assert.AreEqual(0, _okCount);
    }

    [Test]
    public void Escape_through_opened_window_stack_answers_cancel()
    {
        Assert.IsTrue(_dialog.ShowConfirmText(21, "confirm", OnOk, OnCancel));

        // L2GameUI.OnEscape closes the topmost opened window with HideWindow().
        _dialog.HideWindow();

        Assert.AreEqual(1, _cancelCount, "Escape must deliver the Cancel answer to the caller");
        Assert.AreEqual(21, _lastCancelId);
        Assert.IsFalse(_dialog.InUse);
        Assert.IsFalse(_dialog.IsWindowVisible);
        Assert.AreEqual(DisplayStyle.None, Panel().style.display.value);
    }

    VisualElement Panel() => (VisualElement)GetField("_windowEle");

    static bool IsShown(VisualElement e)
    {
        Assert.IsNotNull(e);
        return e.style.display.keyword != StyleKeyword.Null
            ? e.style.display.value != DisplayStyle.None
            : e.resolvedStyle.display != DisplayStyle.None;
    }

    void OnOk(int id, string text) => _okCount++;

    void OnCancel(int id)
    {
        _cancelCount++;
        _lastCancelId = id;
    }

    static string ReadUss() => System.IO.File.ReadAllText(
        System.IO.Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss"));

    static string RuleBody(string uss, string selector)
    {
        int start = uss.IndexOf("\n" + selector, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS rule " + selector);
        int open = uss.IndexOf('{', start);
        int close = uss.IndexOf('}', open);
        return uss.Substring(open, close - open);
    }

    void SetField(string name, object value)
    {
        FieldInfo fi = FindField(name);
        fi.SetValue(_dialog, value);
    }

    object GetField(string name) => FindField(name).GetValue(_dialog);

    FieldInfo FindField(string name)
    {
        System.Type t = typeof(DialogBoxWindow);
        while (t != null)
        {
            FieldInfo fi = t.GetField(name, Any);
            if (fi != null)
                return fi;
            t = t.BaseType;
        }
        Assert.Fail("field " + name);
        return null;
    }
}
