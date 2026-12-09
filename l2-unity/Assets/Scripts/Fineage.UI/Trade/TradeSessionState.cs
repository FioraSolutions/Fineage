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
    /// <summary>True while an exchange is open: from <c>HandleStartTrade</c> until it ends.</summary>
    public bool IsActive { get; private set; }

    /// <summary>True after our OK; the original greys MyList and disables the button once.</summary>
    public bool OwnConfirmed { get; private set; }

    /// <summary>True while the partner's OK is showing (their list is greyed).</summary>
    public bool PartnerConfirmed { get; private set; }

    private bool _closingFromServer;

    /// <summary>
    /// <c>TradeWnd.uc HandleStartTrade</c>: the exchange is open, so a close from here on belongs to it.
    /// A plate the HUD merely hides at load never reaches this, so it can never send a packet.
    /// </summary>
    public void Begin() => IsActive = true;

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
    /// Called from <c>HideWindow</c>. The one place that decides whether <c>RequestTradeDone(false)</c> goes out:
    /// only a live exchange the <b>player</b> closed sends it. A hide at HUD load has no session, and a close the
    /// zone ordered has <see cref="BeginServerClose"/> set, so neither sends anything.
    /// </summary>
    /// <returns><c>true</c> when the packet must be sent.</returns>
    public bool ConsumePlayerClose()
    {
        bool send = IsActive && !_closingFromServer;
        IsActive = false;
        _closingFromServer = false;
        return send;
    }

    /// <summary><c>TradeWnd.uc Clear</c>: a new exchange starts unconfirmed on both sides.</summary>
    public void Reset()
    {
        IsActive = false;
        OwnConfirmed = false;
        PartnerConfirmed = false;
        _closingFromServer = false;
    }
}
