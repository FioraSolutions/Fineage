using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>UIAPI_BUTTON.SetButtonName(button, sysstringId)</c>: the retail button faces carry no text,
/// NCCalculate paints the <b>sysstring</b> over the face.
/// <para>
/// <c>DialogBox.uc OnLoad</c> calls <c>SetButtonName(1337, 1342)</c> (C6: Confirm / Cancel in
/// <see cref="SysStringTable.InterludeSysStringRelativePath"/>).
/// </para>
/// </summary>
public static class InterludeButtonLabel
{
    /// <summary>C6 sysstring 1337 — Confirm on the OK face (<c>DialogBox.uc OnLoad</c>).</summary>
    public const int SysStringOk = 1337;

    /// <summary>C6 sysstring 1342 — Cancel on the Cancel face.</summary>
    public const int SysStringCancel = 1342;

    /// <summary>The table every lookup runs against, named in errors when the table is not loaded.</summary>
    public const string TablePath = "StreamingAssets/" + SysStringTable.InterludeSysStringRelativePath;

    /// <summary>
    /// Paints <paramref name="sysstringId"/> over <paramref name="button"/> as its <c>ButtonLabel</c> child.
    /// </summary>
    /// <exception cref="InterludeDataMissingException">
    /// The table is not loaded or the button control is missing from the layout.
    /// </exception>
    public static void Apply(Button button, int sysstringId, string ownerName)
    {
        if (button == null)
        {
            throw new InterludeDataMissingException(
                "control", "button", ownerName,
                "The window did not resolve the button that carries sysstring " + sysstringId + ".");
        }

        SysStringTable table = TablePacketServices.SysStrings;
        if (table == null)
        {
            throw new InterludeDataMissingException(
                "sysstring table", TablePath, TablePath,
                "TablePacketServices.SysStrings is not bound; sysstring " + sysstringId + " cannot be painted.");
        }

        string text = table.Get(sysstringId);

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

    /// <summary>
    /// The one way a retail button of DialogBox / TradeWnd is wired: a missing button is missing data (named
    /// with the window and control), a present one gets the click sound and the handler. Both windows used to
    /// carry their own copy of this.
    /// </summary>
    public static void Wire(Button button, string controlName, string windowName, Action onClick)
    {
        if (button == null)
        {
            throw new InterludeDataMissingException(
                "control", controlName, windowName + " layout",
                "The button is missing after the layout pass, so it can never be answered.");
        }

        button.AddManipulator(new ButtonClickSoundManipulator(button));
        button.clicked += onClick;
    }
}