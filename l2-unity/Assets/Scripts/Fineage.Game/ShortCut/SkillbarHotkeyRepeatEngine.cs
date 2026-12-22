/// <summary>
/// Hold-to-repeat timing for skillbar hotkeys (Interlude shortcut bar #2568).
/// First fire is on key down; after <see cref="InitialHoldDelaySeconds"/>, fires every
/// <see cref="RepeatIntervalSeconds"/> while the key stays held.
/// </summary>
public static class SkillbarHotkeyRepeatEngine
{
    public const int BarCount = 5;
    public const int SlotCount = 12;

    /// <summary>Delay after the initial KeyDown trigger before the first repeat.</summary>
    public const double InitialHoldDelaySeconds = 0.25;

    /// <summary>Interval between repeat triggers while the key remains held.</summary>
    public const double RepeatIntervalSeconds = 0.22;

    public struct SlotState
    {
        public bool Active;
        public bool SuppressedUntilRelease;
        public double HoldStartTime;
        public double LastTriggerTime;
        public int ModifierFingerprint;
    }

    /// <summary>
    /// Stops hold-repeat for a currently held slot until the player releases the key.
    /// A fresh keypress after release fires immediately.
    /// </summary>
    public static void SuppressUntilRelease(ref SlotState state)
    {
        if (state.Active)
            state.SuppressedUntilRelease = true;
    }

    public struct FrameInput
    {
        public bool Suppressed;
        public bool PressedThisFrame;
        public bool ReleasedThisFrame;
        public bool IsPressed;
        public int ModifierFingerprint;
        public double Now;
    }

    /// <summary>
    /// Advances one slot. Returns whether <paramref name="shouldUseShortcut"/> is true this frame.
    /// </summary>
    public static bool Advance(ref SlotState state, in FrameInput input, bool allowHoldRepeat, out bool shouldUseShortcut)
    {
        shouldUseShortcut = false;

        if (input.Suppressed)
        {
            if (input.ReleasedThisFrame || !input.IsPressed)
                state = default;
            return false;
        }

        if (input.ReleasedThisFrame || !input.IsPressed)
        {
            state = default;
            return false;
        }

        if (input.PressedThisFrame)
        {
            state.Active = true;
            state.SuppressedUntilRelease = false;
            state.HoldStartTime = input.Now;
            state.LastTriggerTime = input.Now;
            state.ModifierFingerprint = input.ModifierFingerprint;
            shouldUseShortcut = true;
            return true;
        }

        if (!state.Active || state.SuppressedUntilRelease)
            return false;

        if (input.ModifierFingerprint != state.ModifierFingerprint)
            return false;

        if (!allowHoldRepeat)
            return false;

        double heldFor = input.Now - state.HoldStartTime;
        if (heldFor < InitialHoldDelaySeconds)
            return false;

        if (input.Now - state.LastTriggerTime < RepeatIntervalSeconds)
            return false;

        state.LastTriggerTime = input.Now;
        shouldUseShortcut = true;
        return true;
    }
}

/// <summary>Shared gates for skillbar hotkeys (chat, text fields, focus loss).</summary>
public static class SkillbarHotkeyRepeatGate
{
    public static bool IsSuppressed(bool applicationFocused, bool chatOpen, bool textInputFocused) =>
        !applicationFocused || chatOpen || textInputFocused;
}

/// <summary>
/// Correlates an active local skill activation attempt with explicit server skill-rejection codes
/// (Fineage.Protocol.SkillProtocol) so a rejected skill stops hold-repeat immediately without letting
/// a late rejection cancel a newer accepted cast or reacting to unrelated messages.
/// </summary>
public sealed class SkillActivationRejectionTracker
{
    public int ActiveSkillId { get; private set; }
    public int AttemptGeneration { get; private set; }
    public bool AwaitingResponse { get; private set; }

    public static bool IsSkillRejectionCode(string code)
    {
        if (string.IsNullOrEmpty(code))
            return false;
        switch (code)
        {
            case "skill_unknown":
            case "skill_passive":
            case "skill_reuse":
            case "skill_mp":
            case "skill_hp":
            case "not_enough_items":
            case "skill_target":
            case "skill_range":
            case "skill_dead":
            case "skill_muted":
            case "skill_no_combat":
            case "skill_effect":
            case "skill_unsuitable_terms":
                return true;
            default:
                return false;
        }
    }

    public int OnRequested(int skillId)
    {
        AttemptGeneration++;
        ActiveSkillId = skillId;
        AwaitingResponse = true;
        return AttemptGeneration;
    }

    public void OnAccepted(int skillId)
    {
        AttemptGeneration++;
        ActiveSkillId = skillId;
        AwaitingResponse = false;
    }

    public bool TryConsumeRejection(string code, out int rejectedSkillId)
    {
        rejectedSkillId = 0;
        if (!AwaitingResponse || !IsSkillRejectionCode(code))
            return false;
        rejectedSkillId = ActiveSkillId;
        AwaitingResponse = false;
        return true;
    }

    public void Reset()
    {
        ActiveSkillId = 0;
        AttemptGeneration = 0;
        AwaitingResponse = false;
    }
}
