/// <summary>
/// Hold-to-repeat timing for skillbar hotkeys (Interlude shortcut bar #2568).
/// First fire is on key down; after <see cref="InitialHoldDelaySeconds"/>, fires every
/// <see cref="RepeatIntervalSeconds"/> while the key stays held.
/// </summary>
public static class SkillbarHotkeyRepeatEngine
{
    public const int BarCount = 3;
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
    /// <summary>Matches <see cref="InputManager.SkillbarModifierFingerprint"/> Alt bit.</summary>
    public const int AltModifierBit = 4;

    /// <param name="modifierFingerprint">
    /// <see cref="InputManager.SkillbarModifierFingerprint"/> (Shift=1, Ctrl=2, Alt=4).
    /// Alt suppresses slot fire so Alt-composites (perf overlay, future page keys) do not use skills.
    /// Ctrl and Shift are not suppressed (force-attack, cast-without-moving).
    /// </param>
    public static bool IsSuppressed(
        bool applicationFocused,
        bool chatOpen,
        bool textInputFocused,
        int modifierFingerprint = 0) =>
        !applicationFocused
        || chatOpen
        || textInputFocused
        || (modifierFingerprint & AltModifierBit) != 0;
}

/// <summary>
/// Bounded FIFO correlation of pending local skill activation attempts with explicit server skill-rejection
/// codes (Fineage.Protocol.SkillProtocol). Server Reject packets carry no request ID, so matching pending
/// activations in FIFO order ensures a late rejection for an earlier skill (e.g. skill 7) never suppresses
/// hold-repeat or cancels the cast state of a newer pending/accepted skill (e.g. skill 8).
/// </summary>
public sealed class SkillActivationRejectionTracker
{
    public const int MaxPendingAttempts = 16;

    readonly struct PendingAttempt
    {
        public readonly int SkillId;
        public readonly int Generation;

        public PendingAttempt(int skillId, int generation)
        {
            SkillId = skillId;
            Generation = generation;
        }
    }

    readonly System.Collections.Generic.Queue<PendingAttempt> _pending =
        new System.Collections.Generic.Queue<PendingAttempt>(MaxPendingAttempts);

    // Requests evicted by the capacity bound: their Rejects may still arrive and are consumed first as
    // uncorrelatable, so they can never shift the queue onto a newer live attempt.
    int _droppedOldestCount;

    public int ActiveSkillId { get; private set; }
    /// <summary>Generation of the latest outgoing request; incremented only by <see cref="OnRequested"/>.</summary>
    public int AttemptGeneration { get; private set; }
    public int DroppedOldestCount => _droppedOldestCount;
    public int PendingCount => _pending.Count;
    public bool AwaitingResponse => _pending.Count > 0;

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
        while (_pending.Count >= MaxPendingAttempts)
        {
            _pending.Dequeue();
            _droppedOldestCount++;
        }
        _pending.Enqueue(new PendingAttempt(skillId, AttemptGeneration));
        return AttemptGeneration;
    }

    public void OnAccepted(int skillId)
    {
        ActiveSkillId = skillId;
        // FIFO: the oldest outstanding request was evicted by the capacity bound; this accept answers it,
        // so absorb it without touching the live queue.
        if (_droppedOldestCount > 0)
        {
            _droppedOldestCount--;
            return;
        }
        // Drain up to and including the matching pending request (any older unanswered requests were
        // already superseded); if none matched (e.g. server-initiated cast), clear stale pending entries.
        bool matched = false;
        int remaining = _pending.Count;
        while (remaining-- > 0)
        {
            PendingAttempt head = _pending.Dequeue();
            if (head.SkillId == skillId)
            {
                matched = true;
                break;
            }
        }
        if (!matched)
            _pending.Clear();
        if (_pending.Count == 0)
            _droppedOldestCount = 0;
    }

    public bool TryConsumeRejection(string code, out int rejectedSkillId) =>
        TryConsumeRejection(code, out rejectedSkillId, out _);

    /// <summary>
    /// Mobius <c>ActionFailed</c>: plain action unlock with no Reject code — correlates to the oldest pending use-skill.
    /// </summary>
    public bool TryConsumeActionFailed(out int skillId) =>
        TryConsumeActionFailed(out skillId, out _);

    public bool TryConsumeActionFailed(out int skillId, out bool isLatestAttempt)
    {
        skillId = 0;
        isLatestAttempt = false;
        if (_droppedOldestCount > 0)
        {
            _droppedOldestCount--;
            return false;
        }

        if (_pending.Count == 0)
            return false;
        PendingAttempt oldest = _pending.Dequeue();
        skillId = oldest.SkillId;
        isLatestAttempt = oldest.Generation == AttemptGeneration && _pending.Count == 0;
        return true;
    }

    public bool TryConsumeRejection(string code, out int rejectedSkillId, out bool isLatestAttempt)
    {
        rejectedSkillId = 0;
        isLatestAttempt = false;
        if (!IsSkillRejectionCode(code))
            return false;
        if (_droppedOldestCount > 0)
        {
            _droppedOldestCount--;
            return false;
        }
        if (_pending.Count == 0)
            return false;
        PendingAttempt oldest = _pending.Dequeue();
        rejectedSkillId = oldest.SkillId;
        isLatestAttempt = oldest.Generation == AttemptGeneration && _pending.Count == 0;
        return true;
    }

    public void Reset()
    {
        _pending.Clear();
        _droppedOldestCount = 0;
        ActiveSkillId = 0;
        AttemptGeneration = 0;
    }
}
