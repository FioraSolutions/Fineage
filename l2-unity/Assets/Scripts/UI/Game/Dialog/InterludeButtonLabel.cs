using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>UIAPI_BUTTON.SetButtonName(button, sysstringId)</c>: the retail button faces carry no text,
/// NCCalculate paints the <b>sysstring</b> over the face.
/// <para>
/// <c>DialogBox.uc OnLoad</c> calls <c>SetButtonName(1337, 1342)</c>. Those two numbers are sysstrings, not
/// system messages: <c>SysString_Classic-eu.txt</c> has 1337 = "OK" and 1342 = "Cancel", while the system
/// message table holds unrelated rows at the same ids ("This will terminate the replay…", "You are already
/// logged in."). Reading them from <c>SystemMessages</c> painted those sentences across the buttons.
/// </para>
/// </summary>
public static class InterludeButtonLabel
{
    /// <summary><c>SysString_Classic</c> 1337 — the OK face label <c>DialogBox.uc OnLoad</c> names.</summary>
    public const int SysStringOk = 1337;

    /// <summary><c>SysString_Classic</c> 1342 — the Cancel face label.</summary>
    public const int SysStringCancel = 1342;

    /// <summary>The table every lookup runs against, named in the error when an id is absent.</summary>
    public const string TablePath = "StreamingAssets/Data/Meta/SysString_Classic-eu.txt";

    /// <summary>
    /// Paints <paramref name="sysstringId"/> over <paramref name="button"/> as its <c>ButtonLabel</c> child.
    /// </summary>
    /// <exception cref="InterludeDataMissingException">
    /// The table is not loaded or has no row for <paramref name="sysstringId"/>. A button whose face cannot
    /// be labelled is a broken dialog: the player has no way to tell OK from Cancel.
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
        if (string.IsNullOrEmpty(text))
        {
            throw new InterludeDataMissingException(
                "sysstring", sysstringId.ToString(), TablePath,
                "[" + ownerName + "] the button face would stay blank.");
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
