/// <summary><c>DialogBox.uc EDialogType</c>: which controls a style shows.</summary>
public enum DialogBoxStyle
{
    /// <summary>Style 0: OK + Cancel, centred on screen.</summary>
    Confirm = 0,

    /// <summary>Style 1: a single centred OK.</summary>
    Alert = 1,

    /// <summary>Style 2: OK + Cancel + read/write text box.</summary>
    Text = 2,

    /// <summary>Style 3: centred OK + read/write text box.</summary>
    TextAlert = 3,

    /// <summary>Style 4: OK + Cancel (clan/party text dialogs).</summary>
    ConfirmText = 4,

    /// <summary>Style 5: centred OK (informational).</summary>
    Info = 5,

    /// <summary>Style 6: OK + Cancel + number pad; the answer is a count.</summary>
    NumberPad = 6,

    /// <summary>
    /// Style 7: OK + Cancel + the minibar progress timer, anchored to the bottom of the screen. This is the
    /// trade request (TradeWnd.uc <c>DialogShow(7, ...)</c>, 10 s) and the party invitation (15 s,
    /// Mobius <c>Player.REQUEST_TIMEOUT</c>).
    /// </summary>
    Progress = 7
}

/// <summary>
/// A request dialog owns exactly one id while its <c>DialogBox</c> is open. <c>DialogBox.uc SetID</c> is a
/// single int, so the id identifies the caller and its callback: two ids must never share a number.
/// </summary>
public static class DialogBoxIds
{
    /// <summary>TradeWnd.uc <c>DIALOG_ID_TRADE_REQUEST</c> — accepts / declines the incoming trade.</summary>
    public const int TradeRequest = 0;

    /// <summary>TradeWnd.uc <c>DIALOG_ID_ITEM_NUMBER</c> — how many of the stack to move into MyList.</summary>
    public const int TradeItemCount = 1;

    /// <summary>Party invitation (AskJoinParty answer).</summary>
    public const int PartyInvitation = 2;

    /// <summary>DuelManager.uc <c>DIALOG_ASK_START</c> — accepts / declines an incoming duel challenge.</summary>
    public const int DuelAsk = 3;

    /// <summary>RecipeBookWnd.uc destroy confirm (<c>DialogShow(4)</c> / event 1710).</summary>
    public const int RecipeBookDestroy = 4;

    /// <summary>PetWnd.uc <c>DIALOG_GIVEITEMTOPET</c> (2222) — stack count when giving / taking pet items.</summary>
    public const int PetGiveItemCount = 5;

    /// <summary><c>ShopWnd.uc</c> / <c>PrivateShopWnd.uc</c> DIALOG_TOP_TO_BOTTOM (111) — top list → cart qty.</summary>
    public const int ShopTopToBottom = 111;

    /// <summary><c>ShopWnd.uc</c> / <c>PrivateShopWnd.uc</c> DIALOG_BOTTOM_TO_TOP (222) — cart → top qty.</summary>
    public const int ShopBottomToTop = 222;

    /// <summary><c>PrivateShopWnd.uc</c> DIALOG_EDIT_SHOP_MESSAGE (555) — store display message (style 2 text box).</summary>
    public const int EditShopMessage = 555;
}
