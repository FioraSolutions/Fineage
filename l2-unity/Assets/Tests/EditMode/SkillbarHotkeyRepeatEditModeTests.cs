using NUnit.Framework;

/// <summary>Skillbar hold-to-repeat timing and policy (#2568).</summary>
public sealed class SkillbarHotkeyRepeatEditModeTests
{
    static SkillbarHotkeyRepeatEngine.FrameInput Press(double now, int modifier = 0) =>
        new()
        {
            Suppressed = false,
            PressedThisFrame = true,
            ReleasedThisFrame = false,
            IsPressed = true,
            ModifierFingerprint = modifier,
            Now = now,
        };

    static SkillbarHotkeyRepeatEngine.FrameInput Hold(double now, int modifier = 0) =>
        new()
        {
            Suppressed = false,
            PressedThisFrame = false,
            ReleasedThisFrame = false,
            IsPressed = true,
            ModifierFingerprint = modifier,
            Now = now,
        };

    static SkillbarHotkeyRepeatEngine.FrameInput Release(double now) =>
        new()
        {
            Suppressed = false,
            PressedThisFrame = false,
            ReleasedThisFrame = true,
            IsPressed = false,
            Now = now,
        };

    static SkillbarHotkeyRepeatEngine.FrameInput SuppressedHold(double now) =>
        new()
        {
            Suppressed = true,
            PressedThisFrame = false,
            ReleasedThisFrame = false,
            IsPressed = true,
            Now = now,
        };

    [Test]
    public void Key_down_fires_once_immediately()
    {
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0), allowHoldRepeat: true, out bool fire));
        Assert.IsTrue(fire);
    }

    [Test]
    public void Hold_repeats_after_initial_delay_and_interval()
    {
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0), true, out bool first);
        Assert.IsTrue(first);

        double delay = SkillbarHotkeyRepeatEngine.InitialHoldDelaySeconds;
        double interval = SkillbarHotkeyRepeatEngine.RepeatIntervalSeconds;

        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(delay * 0.5), true, out bool early));
        Assert.IsFalse(early);

        double firstRepeatAt = delay + 0.01;
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(firstRepeatAt), true, out bool repeat1));
        Assert.IsTrue(repeat1);

        Assert.IsFalse(
            SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(firstRepeatAt + interval * 0.5), true, out bool tooSoon));
        Assert.IsFalse(tooSoon);

        double secondRepeatAt = firstRepeatAt + interval + 0.01;
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(secondRepeatAt), true, out bool repeat2));
        Assert.IsTrue(repeat2);
    }

    [Test]
    public void Key_up_clears_state_and_stops_repeat()
    {
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0), true, out _);
        SkillbarHotkeyRepeatEngine.Advance(ref state, Release(0.5), true, out bool onRelease);
        Assert.IsFalse(onRelease);

        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(1.0), true, out bool afterRelease));
        Assert.IsFalse(afterRelease);
    }

    [Test]
    public void Suppressed_while_chat_or_text_input_blocks_triggers()
    {
        Assert.IsTrue(SkillbarHotkeyRepeatGate.IsSuppressed(applicationFocused: true, chatOpen: true, textInputFocused: false));
        Assert.IsTrue(SkillbarHotkeyRepeatGate.IsSuppressed(true, false, textInputFocused: true));
        Assert.IsTrue(SkillbarHotkeyRepeatGate.IsSuppressed(applicationFocused: false, false, false));
        Assert.IsFalse(SkillbarHotkeyRepeatGate.IsSuppressed(true, false, false));
        Assert.IsTrue(SkillbarHotkeyRepeatGate.IsSuppressed(true, false, false, modifierFingerprint: 4));

        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0), true, out _);
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, SuppressedHold(0.4), true, out bool blocked));
        Assert.IsFalse(blocked);
    }

    [Test]
    public void Modifier_change_while_held_suppresses_repeat_until_release()
    {
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0, modifier: 0), true, out _);

        double afterDelay = SkillbarHotkeyRepeatEngine.InitialHoldDelaySeconds + 0.05;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(afterDelay, modifier: 1), true, out bool modChanged));
        Assert.IsFalse(modChanged);

        SkillbarHotkeyRepeatEngine.Advance(ref state, Release(afterDelay), true, out _);
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, Press(afterDelay + 1, modifier: 1), true, out bool fresh));
        Assert.IsTrue(fresh);
    }

    [Test]
    public void Toggle_action_shortcuts_skip_hold_repeat_policy()
    {
        var sit = new Shortcut(2, 0, Shortcut.TYPE_ACTION, (int)ActionType.Sit, 0);
        var walkRun = new Shortcut(3, 0, Shortcut.TYPE_ACTION, (int)ActionType.WalkRun, 0);
        Assert.IsFalse(SkillbarHotkeyRepeatPolicy.AllowHoldRepeat(sit, null, null));
        Assert.IsFalse(SkillbarHotkeyRepeatPolicy.AllowHoldRepeat(walkRun, null, null));

        var toggleSkill = new Shortcut(0, 0, Shortcut.TYPE_SKILL, 226, 1);
        Assert.IsFalse(SkillbarHotkeyRepeatPolicy.AllowHoldRepeat(toggleSkill, (id, _) => id == 226, null));

        var soulShot = new Shortcut(1, 0, Shortcut.TYPE_ITEM, 5, 1835);
        Assert.IsFalse(SkillbarHotkeyRepeatPolicy.AllowHoldRepeat(soulShot, null, id => id == 1835));
    }

    [Test]
    public void When_hold_repeat_disabled_only_initial_key_down_fires()
    {
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);
        SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0), allowHoldRepeat: false, out bool first);
        Assert.IsTrue(first);

        double afterDelay = SkillbarHotkeyRepeatEngine.InitialHoldDelaySeconds + SkillbarHotkeyRepeatEngine.RepeatIntervalSeconds;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(afterDelay), allowHoldRepeat: false, out bool repeat));
        Assert.IsFalse(repeat);
    }

    [Test]
    public void Player_shortcuts_wires_hold_repeat_engine()
    {
        string helpers = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath + "/Scripts/Game/ShortCut/PlayerShortcuts.Helpers.cs");
        Assert.That(helpers, Does.Contain("SkillbarHotkeyRepeatEngine.Advance"));
        Assert.That(helpers, Does.Contain("SkillbarHotkeyRepeatPolicy.AllowHoldRepeat"));
        Assert.That(helpers, Does.Contain("SkillToggleRules.IsToggle"));
        Assert.That(helpers, Does.Contain("SkillbarHotkeyRepeatGate.IsSuppressed"));

        string input = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath + "/Scripts/Input/InputManager.Handlers.Helpers.cs");
        Assert.That(input, Does.Contain("SkillbarHeld"));
        Assert.That(input, Does.Contain("WasReleasedThisFrame"));
    }

    [Test]
    public void Rejected_skill_stops_hold_repeat_immediately_and_fresh_keypress_works()
    {
        var tracker = new SkillActivationRejectionTracker();
        var state = default(SkillbarHotkeyRepeatEngine.SlotState);

        // Initial keypress fires skill 7 (Sonic Storm)
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, Press(0.0), allowHoldRepeat: true, out bool first));
        Assert.IsTrue(first);
        tracker.OnRequested(7);

        // Server rejects with skill_unsuitable_terms (not enough charges)
        Assert.IsTrue(tracker.TryConsumeRejection("skill_unsuitable_terms", out int rejectedId));
        Assert.AreEqual(7, rejectedId);
        SkillbarHotkeyRepeatEngine.SuppressUntilRelease(ref state);

        // Holding the key past initial delay + repeat interval must NOT repeat
        double afterDelay = SkillbarHotkeyRepeatEngine.InitialHoldDelaySeconds + SkillbarHotkeyRepeatEngine.RepeatIntervalSeconds + 0.05;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, Hold(afterDelay), allowHoldRepeat: true, out bool repeat));
        Assert.IsFalse(repeat);

        // Release and press again -> works immediately
        var release = new SkillbarHotkeyRepeatEngine.FrameInput { ReleasedThisFrame = true, IsPressed = false, Now = afterDelay + 0.1 };
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref state, release, allowHoldRepeat: true, out _));
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref state, Press(afterDelay + 0.2), allowHoldRepeat: true, out bool fresh));
        Assert.IsTrue(fresh);
    }

    [Test]
    public void Late_rejection_after_new_cast_accepted_does_not_cancel_new_cast_and_unrelated_reject_ignored()
    {
        var tracker = new SkillActivationRejectionTracker();
        tracker.OnRequested(7);
        // Unrelated reject code must not consume the attempt
        Assert.IsFalse(tracker.TryConsumeRejection("enchant_scroll_missing", out _));
        Assert.IsTrue(tracker.AwaitingResponse);

        // New skill 8 is accepted by server (MagicSkillUse arrived)
        tracker.OnAccepted(8);
        Assert.IsFalse(tracker.AwaitingResponse);

        // Late skill_unsuitable_terms from earlier skill 7 must NOT cancel accepted skill 8
        Assert.IsFalse(tracker.TryConsumeRejection("skill_unsuitable_terms", out _));
    }

    [Test]
    public void Late_rejection_for_skill_7_after_skill_8_requested_does_not_suppress_or_cancel_skill_8()
    {
        var tracker = new SkillActivationRejectionTracker();
        var slot7 = default(SkillbarHotkeyRepeatEngine.SlotState);
        var slot8 = default(SkillbarHotkeyRepeatEngine.SlotState);

        // Player presses skill 7, then immediately presses skill 8 before MagicSkillUse arrives
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref slot7, Press(0.0), allowHoldRepeat: true, out _));
        tracker.OnRequested(7);
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref slot8, Press(0.05), allowHoldRepeat: true, out _));
        tracker.OnRequested(8);
        Assert.AreEqual(2, tracker.PendingCount);

        // Late Reject arrives for skill 7 (FIFO oldest)
        Assert.IsTrue(tracker.TryConsumeRejection("skill_unsuitable_terms", out int rejectedId, out bool isLatest));
        Assert.AreEqual(7, rejectedId, "FIFO rejection must attribute to skill 7, not skill 8");
        Assert.IsFalse(isLatest, "skill 8 is still pending, so skill 7 reject must NOT reset skill 8 cast state");
        Assert.AreEqual(1, tracker.PendingCount);

        // Only skill 7 slot is suppressed; skill 8 continues hold-repeat normally
        SkillbarHotkeyRepeatEngine.SuppressUntilRelease(ref slot7);
        double afterDelay = 0.05 + SkillbarHotkeyRepeatEngine.InitialHoldDelaySeconds + SkillbarHotkeyRepeatEngine.RepeatIntervalSeconds + 0.05;
        Assert.IsFalse(SkillbarHotkeyRepeatEngine.Advance(ref slot7, Hold(afterDelay), allowHoldRepeat: true, out _));
        Assert.IsTrue(SkillbarHotkeyRepeatEngine.Advance(ref slot8, Hold(afterDelay), allowHoldRepeat: true, out bool repeat8));
        Assert.IsTrue(repeat8, "skill 8 repeat must remain unaffected by late skill 7 reject");

        // Reset clears pending queue cleanly (disconnect / session teardown)
        tracker.Reset();
        Assert.AreEqual(0, tracker.PendingCount);
        Assert.IsFalse(tracker.AwaitingResponse);
    }

    [Test]
    public void Older_accept_then_latest_rejection_resets_stale_skill_state()
    {
        var tracker = new SkillActivationRejectionTracker();
        tracker.OnRequested(7);
        tracker.OnRequested(8);
        tracker.OnAccepted(7);
        Assert.AreEqual(2, tracker.AttemptGeneration, "accept must not bump the request generation");

        Assert.IsTrue(tracker.TryConsumeRejection("skill_unsuitable_terms", out int rejectedId, out bool isLatest));
        Assert.AreEqual(8, rejectedId);
        Assert.IsTrue(isLatest, "skill 8 is the latest request, so its reject must reset stale skill state");
        Assert.IsFalse(tracker.AwaitingResponse);
    }

    [Test]
    public void ActionFailed_unlocks_oldest_pending_skill_like_plain_reject()
    {
        var tracker = new SkillActivationRejectionTracker();
        tracker.OnRequested(7);
        tracker.OnRequested(8);

        Assert.IsTrue(tracker.TryConsumeActionFailed(out int skillId, out bool isLatest));
        Assert.AreEqual(7, skillId);
        Assert.IsFalse(isLatest);
        Assert.AreEqual(1, tracker.PendingCount);
    }

    [Test]
    public void Overflowed_requests_consume_rejects_as_uncorrelatable_without_matching_newer_skill()
    {
        var tracker = new SkillActivationRejectionTracker();
        for (int i = 0; i < SkillActivationRejectionTracker.MaxPendingAttempts; i++)
            tracker.OnRequested(7);
        tracker.OnRequested(8);
        Assert.AreEqual(1, tracker.DroppedOldestCount);

        Assert.IsFalse(tracker.TryConsumeRejection("skill_unsuitable_terms", out _), "the dropped request's reject is not correlatable");
        Assert.AreEqual(0, tracker.DroppedOldestCount);
        Assert.IsTrue(tracker.TryConsumeRejection("skill_unsuitable_terms", out int rejectedId));
        Assert.AreEqual(7, rejectedId);

        tracker.Reset();
        Assert.AreEqual(0, tracker.DroppedOldestCount);
        Assert.AreEqual(0, tracker.PendingCount);
    }

    [Test]
    public void Accept_for_overflow_dropped_request_is_absorbed_and_next_reject_matches_live_request()
    {
        var tracker = new SkillActivationRejectionTracker();
        for (int i = 0; i < SkillActivationRejectionTracker.MaxPendingAttempts; i++)
            tracker.OnRequested(7);
        tracker.OnRequested(8);
        Assert.AreEqual(1, tracker.DroppedOldestCount);
        Assert.AreEqual(SkillActivationRejectionTracker.MaxPendingAttempts, tracker.PendingCount);

        // Server accepts the dropped (oldest) request: absorbed, live queue untouched.
        tracker.OnAccepted(7);
        Assert.AreEqual(0, tracker.DroppedOldestCount);
        Assert.AreEqual(SkillActivationRejectionTracker.MaxPendingAttempts, tracker.PendingCount);

        // Next reject belongs to the oldest live request: not swallowed, not shifted.
        Assert.IsTrue(tracker.TryConsumeRejection("skill_reuse", out int rejectedId, out bool isLatest));
        Assert.AreEqual(7, rejectedId);
        Assert.IsFalse(isLatest);
        while (tracker.PendingCount > 1)
            Assert.IsTrue(tracker.TryConsumeRejection("skill_reuse", out _));
        Assert.IsTrue(tracker.TryConsumeRejection("skill_reuse", out rejectedId, out isLatest));
        Assert.AreEqual(8, rejectedId);
        Assert.IsTrue(isLatest);
    }
}
