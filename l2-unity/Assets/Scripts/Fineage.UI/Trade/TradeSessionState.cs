using System;

/// <summary>
/// The state of one exchange, split out of <c>TradeWnd</c> so the confirm / close rules are testable.
/// <para>
/// <c>TradeWnd.uc</c> keeps two confirm flags and one "the zone is closing me" flag. The flag matters: a close
/// the zone ordered (<c>HandleTradeDone</c> → <c>UIAPI_WINDOW.HideWindow</c>) must not send
/// <c>RequestTradeDone</c> back, because the session is already over and the packet raced the next trade.
/// Only a close the <b>player</b> caused ends the exchange from this side.
/// </para>
/// </summary>
public sealed class TradeSessionState
{
    /// <summary>True after our OK; the original greys MyList and disables the button once.</summary>
    public bool OwnConfirmed { get; private set; }

    /// <summary>True while the partner's OK is showing (their list is greyed).</summary>
    public bool PartnerConfirmed { get; private set; }

    private bool _closingFromServer;

    /// <summary>
    /// <c>TradeWnd.uc OnClickButton OKButton</c>: a second press must not send a second confirm.
    /// </summary>
    /// <returns><c>false</c> when our side had already confirmed.</returns>
    public bool ConfirmOwn()
    {
        if (OwnConfirmed)
            return false;

        OwnConfirmed = true;
        return true;
    }

    /// <summary><c>HandleTradeOwnOK</c> / <c>HandleTradeOtherOK</c> from the zone.</summary>
    public void SetOwnConfirmed(bool confirmed) => OwnConfirmed = confirmed;

    /// <summary><c>HandleTradeOtherOK</c> from the zone.</summary>
    public void SetPartnerConfirmed(bool confirmed) => PartnerConfirmed = confirmed;

    /// <summary>
    /// <c>TradeWnd.uc HandleTradeDone</c>: the zone ended the session, so the hide that follows is not a
    /// player cancel.
    /// </summary>
    public void BeginServerClose() => _closingFromServer = true;

    /// <summary>
    /// Called from <c>HideWindow</c>.
    /// </summary>
    /// <returns>
    /// <c>true</c> when the player closed the window and <c>RequestTradeDone(false)</c> must be sent;
    /// <c>false</c> when the zone ordered the close. The flag is consumed either way, so the next close is a
    /// player close again.
    /// </returns>
    public bool ConsumePlayerClose()
    {
        bool playerClosed = !_closingFromServer;
        _closingFromServer = false;
        return playerClosed;
    }

    /// <summary><c>TradeWnd.uc Clear</c>: a new exchange starts unconfirmed on both sides.</summary>
    public void Reset()
    {
        OwnConfirmed = false;
        PartnerConfirmed = false;
        _closingFromServer = false;
    }
}
