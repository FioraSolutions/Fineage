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
}