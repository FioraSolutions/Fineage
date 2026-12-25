using System;
using UnityEngine.UIElements;

/// <summary>
/// Interlude <c>DialogBox</c> (interface.xdat 434×128, body 306×128 on <c>Calculate12_back</c>).
/// <para>
/// This is the one modal in the game: <c>DialogBox.uc</c> drives every style through
/// <c>ShowDialog(EDialogType, Message, Target)</c> — OK/Cancel (0, 4), CentreOK (1, 5), the edit box
/// (2, 3), the number pad (6) and the timed Yes/No (7). The trade request and the party invitation are both
/// style 7, so they share this window instead of carrying their own plates.
/// </para>
/// <para>
/// The plate, body, message box, progress track, the three buttons and the number pad are authored as a
/// native flex layout in <c>DialogBox.uxml</c> + <c>.il-native-dialog*</c> in <c>L2StyleSheet.uss</c>; this
/// class only switches styles, fills the message and runs the countdown the original runs with
/// <c>UIAPI_PROGRESSCTRL</c>.
/// </para>
/// </summary>
public partial class DialogBoxWindow : L2PopupWindow
{
    private static DialogBoxWindow _instance;

    /// <summary>xdat window name, shared by every style.</summary>
    public const string LayoutName = "DialogBox";

    [Obsolete("Use [Inject] / PacketServices instead")]
    public static DialogBoxWindow Instance => _instance;
}
