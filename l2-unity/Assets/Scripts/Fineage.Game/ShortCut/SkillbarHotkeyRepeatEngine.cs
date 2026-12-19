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
        public double HoldStartTime;
        public double LastTriggerTime;
        public int ModifierFingerprint;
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
            state.HoldStartTime = input.Now;
            state.LastTriggerTime = input.Now;
            state.ModifierFingerprint = input.ModifierFingerprint;
            shouldUseShortcut = true;
            return true;
        }

        if (!state.Active)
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