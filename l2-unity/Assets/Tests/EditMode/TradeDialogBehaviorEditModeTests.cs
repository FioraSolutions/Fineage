using NUnit.Framework;

/// <summary>
/// Behaviour the trade window and the shared request dialog must keep, independent of the UXML tree:
/// the load arithmetic, the <c>$c1</c> / <c>$s1</c> substitution and the "DialogBox in Use" gate.
/// </summary>
/// <remarks>
/// These run in <c>Fineage.EditModeTests</c>, which references <c>Fineage.UI</c> but not Assembly-CSharp, so
/// the seams live in <c>Fineage.UI</c> (<see cref="TradeLoad"/>, <see cref="InterludeSystemMsgTemplate"/>,
/// <see cref="InterludeModalGate"/>) and the windows call them instead of re-implementing the rule.
/// </remarks>
public sealed class TradeDialogBehaviorEditModeTests
{
    // ---------------------------------------------------------------- InvenWeight (TradeWnd.uc)

    [Test]
    public void Offered_stack_weighs_count_times_weight()
    {
        // HandleTradeAddItem moves the readout by ItemNum * Weight: 50 potions at 5 weigh 250, not 5.
        Assert.AreEqual(250L, TradeLoad.ItemWeight(50, 5));
        Assert.AreEqual(0L, TradeLoad.ItemWeight(0, 5));
        Assert.AreEqual(5L, TradeLoad.ItemWeight(1, 5));
    }

    [Test]
    public void Counter_is_bag_minus_our_offer_plus_theirs()
    {
        // MyList ReduceWeight (our pieces leave the bag), OtherList AddWeight (the partner's come in).
        Assert.AreEqual(1000L, TradeLoad.Current(1000, 0, 0));
        Assert.AreEqual(800L, TradeLoad.Current(1000, 200, 0));
        Assert.AreEqual(1150L, TradeLoad.Current(1000, 200, 350));
    }

    [Test]
    public void Percent_clamps_to_the_retail_gauge_range()
    {
        Assert.AreEqual(50, TradeLoad.Percent(500, 1000));
        Assert.AreEqual(100, TradeLoad.Percent(2000, 1000), "overload never prints above 100%");
        Assert.AreEqual(0, TradeLoad.Percent(-5, 1000), "an offer larger than the bag never prints below 0%");
        Assert.AreEqual(0, TradeLoad.Percent(500, 0), "a missing max is 0, not a divide-by-zero");
    }

    [Test]
    public void A_new_exchange_starts_from_the_bag_again()
    {
        // Clear() zeroes both counters (ZeroWeight); the partner's weight must not survive into the next trade.
        long bag = 1000;
        long own = 200;
        long partner = 350;
        Assert.AreEqual(1150L, TradeLoad.Current(bag, own, partner));

        own = 0;
        partner = 0;
        Assert.AreEqual(bag, TradeLoad.Current(bag, own, partner), "both offer counters reset together");
    }

    // ------------------------------------------------- MakeFullSystemMsg (DialogBox.uc)

    [Test]
    public void Trade_question_fills_the_c1_spelling()
    {
        // SystemMsg_Classic-eu 100: "$c1 is requesting a trade. Do you wish to continue?"
        string text = InterludeSystemMsgTemplate.Fill(
            "$c1 is requesting a trade. Do you wish to continue?", "Nikita");
        Assert.AreEqual("Nikita is requesting a trade. Do you wish to continue?", text);
    }

    [Test]
    public void Party_question_fills_the_c1_spelling()
    {
        // 66: "$c1 is inviting you to join a party. Do you accept the invitation?"
        string text = InterludeSystemMsgTemplate.Fill(
            "$c1 is inviting you to join a party. Do you accept the invitation?", "Nikita");
        Assert.AreEqual("Nikita is inviting you to join a party. Do you accept the invitation?", text);
    }

    [Test]
    public void Both_spellings_of_a_slot_are_filled()
    {
        // The table uses $s1 and $c1 interchangeably for the same slot; both spellings must be filled with
        // that slot's value. A formatter that handles only one spelling leaves a raw token on screen.
        Assert.AreEqual("A/A", InterludeSystemMsgTemplate.Fill("$s1/$c1", "A"));
        Assert.AreEqual("A/B", InterludeSystemMsgTemplate.Fill("$s1/$s2", "A", "B"));
    }

    [Test]
    public void Unused_slots_are_dropped_instead_of_printed()
    {
        Assert.AreEqual("Nikita did it.", InterludeSystemMsgTemplate.Fill("$c1 did it.$s3", "Nikita"));
        Assert.AreEqual("", InterludeSystemMsgTemplate.Fill("$s9", "Nikita"));
    }

    [Test]
    public void The_trade_and_party_rows_use_the_c1_spelling_in_the_shipped_table()
    {
        // Guards the data the formatter is built for: if the table is ever re-extracted with $s1 only, the
        // formatter still works, but a revert to $c1-only filling would silently blank the name again.
        string table = System.IO.File.ReadAllText(
            System.IO.Path.Combine(
                UnityEngine.Application.streamingAssetsPath, "Data/Meta/SystemMsg_Classic-eu.txt"));
        StringAssert.Contains("id=100", table);
        StringAssert.Contains("$c1 is requesting a trade", table);
        StringAssert.Contains("id=66", table);
        StringAssert.Contains("$c1 is inviting you to join a party", table);
    }

    // ------------------------------------------------- m_bInUse (DialogBox.uc ShowDialog)

    [Test]
    public void Second_question_is_refused_and_keeps_the_first()
    {
        var gate = new InterludeModalGate();
        Assert.IsTrue(gate.TryBegin(id: 0, style: 7), "the trade request opens the dialog");
        Assert.AreEqual(0, gate.Id);
        Assert.AreEqual(7, gate.Style);

        Assert.IsFalse(gate.TryBegin(id: 2, style: 7), "a party invite cannot replace it");
        Assert.AreEqual(0, gate.Id, "the visible question keeps its id");
        Assert.AreEqual(7, gate.Style);
        Assert.IsTrue(gate.InUse);
    }

    [Test]
    public void Answering_releases_the_gate_for_the_next_question()
    {
        var gate = new InterludeModalGate();
        Assert.IsTrue(gate.TryBegin(id: 0, style: 7));

        gate.End();
        Assert.IsFalse(gate.InUse);
        Assert.AreEqual(-1, gate.Id);
        Assert.AreEqual(-1, gate.Style);

        Assert.IsTrue(gate.TryBegin(id: 2, style: 7), "the next request is accepted after the first answers");
        Assert.AreEqual(2, gate.Id);
    }

    [Test]
    public void Number_pad_and_request_never_share_the_dialog()
    {
        // The stack count (id 1, style 6) is open when a trade request (id 0, style 7) arrives.
        var gate = new InterludeModalGate();
        Assert.IsTrue(gate.TryBegin(id: 1, style: 6));
        Assert.IsFalse(gate.TryBegin(id: 0, style: 7));
        Assert.AreEqual(6, gate.Style, "the count pad stays the visible question");
    }

    // ------------------------------------------------- TradeWnd confirm / close (TradeWnd.uc)

    [Test]
    public void Our_ok_is_sent_once_per_exchange()
    {
        // TradeWnd.uc OnClickButton OKButton disables the button after the first confirm.
        var session = new TradeSessionState();
        Assert.IsTrue(session.ConfirmOwn());
        Assert.IsTrue(session.OwnConfirmed);
        Assert.IsFalse(session.ConfirmOwn(), "a second press must not send a second TradeDone");
    }

    [Test]
    public void Zone_close_does_not_send_a_player_cancel()
    {
        // HandleTradeDone → HideWindow: the session is already over, RequestTradeDone must not follow.
        var session = new TradeSessionState();
        session.Begin();
        session.BeginServerClose();
        Assert.IsFalse(session.ConsumePlayerClose(), "a server close is not a player close");
    }

    [Test]
    public void Player_close_still_cancels_the_exchange()
    {
        var session = new TradeSessionState();
        session.Begin();
        Assert.IsTrue(session.ConsumePlayerClose(), "walking away / closing the plate ends the exchange");
    }

    [Test]
    public void A_hide_with_no_exchange_sends_nothing()
    {
        // L2GameUI.Load.Core.cs hides every plate while building the HUD; no exchange exists yet, so the
        // session — not the window's visibility — is what keeps the stray TradeDone(false) off the wire.
        var session = new TradeSessionState();
        Assert.IsFalse(session.IsActive);
        Assert.IsFalse(session.ConsumePlayerClose(), "a HUD-load hide must not send RequestTradeDone");
    }

    [Test]
    public void A_second_hide_after_the_exchange_ended_sends_nothing()
    {
        var session = new TradeSessionState();
        session.Begin();
        Assert.IsTrue(session.ConsumePlayerClose());
        Assert.IsFalse(session.ConsumePlayerClose(), "the exchange is over; a repeat hide sends nothing");
    }

    [Test]
    public void The_close_flag_is_consumed_by_the_next_close()
    {
        var session = new TradeSessionState();
        session.Begin();
        session.BeginServerClose();
        Assert.IsFalse(session.ConsumePlayerClose());
        session.Begin();
        Assert.IsTrue(session.ConsumePlayerClose(), "the next exchange's close is a player close again");
    }

    [Test]
    public void New_exchange_starts_unconfirmed_and_without_a_pending_server_close()
    {
        var session = new TradeSessionState();
        session.Begin();
        session.ConfirmOwn();
        session.SetPartnerConfirmed(true);
        session.BeginServerClose();

        session.Reset();

        Assert.IsFalse(session.IsActive, "the exchange is not live until the next TradeStart");
        Assert.IsFalse(session.OwnConfirmed, "OK is enabled again for the next trade");
        Assert.IsFalse(session.PartnerConfirmed);
        Assert.IsFalse(session.ConsumePlayerClose(), "no stale server-close flag survives the reset");
    }
}
