using System;
using System.Collections.Generic;

/// <summary>
/// Retail Interlude idle ambient vocals: one co-timed alternative per wait slot (unicorn_boxer Wait stacks
/// unicorn_b_wait / unicorn_b_wait_idle at the same frame; gremlin Wait spreads chirps at distinct times).
/// Npcgrp <c>sound_random</c> throttles non-combat idle notify playback for monsters, summons, and pets.
/// </summary>
public static class AnimNotifyIdleVocalPlayback
{
    const long TimeScale = 1_000_000L;

    public static bool IsIdleAmbientSequence(string sequence)
    {
        if (string.IsNullOrEmpty(sequence))
            return false;
        string n = sequence.ToLowerInvariant();
        return n.StartsWith("atkwait", StringComparison.Ordinal)
            || n.StartsWith("spwait", StringComparison.Ordinal)
            || n.StartsWith("wait", StringComparison.Ordinal);
    }

    public static bool ShouldCoalesceIdleVocal(AnimNotifyBinding binding) =>
        binding != null
        && binding.ClassName == "AnimNotify_Sound"
        && !binding.SurfaceStep
        && IsIdleAmbientSequence(binding.Sequence);

    public static bool AppliesNpcgrpSoundRandom(AnimNotifyBinding binding) =>
        ShouldCoalesceIdleVocal(binding);

    public static long CoTimeKey(float normalizedTime) =>
        (long)Math.Round(normalizedTime * TimeScale);

    public static int IdleVocalSelectionWeight(AnimNotifyBinding binding)
    {
        if (binding == null)
            return 0;
        int random = binding.Random;
        if (random == AnimNotifyBinding.NoRandom || random >= 100)
            return 100;
        if (random <= 0)
            return 0;
        return random;
    }

    /// <summary>
    /// Picks one binding from co-timed idle vocal rows (weighted by authored Random).
    /// </summary>
    public static AnimNotifyBinding PickCoTimedIdleVocal(
        IReadOnlyList<AnimNotifyBinding> bindings,
        Func<int, int, int> range)
    {
        if (bindings == null || bindings.Count == 0)
            return null;
        if (bindings.Count == 1)
            return bindings[0];

        int total = 0;
        for (int i = 0; i < bindings.Count; i++)
            total += IdleVocalSelectionWeight(bindings[i]);
        if (total <= 0)
            return null;

        int roll = range(1, total + 1);
        int acc = 0;
        for (int i = 0; i < bindings.Count; i++)
        {
            acc += IdleVocalSelectionWeight(bindings[i]);
            if (roll <= acc)
                return bindings[i];
        }

        return bindings[bindings.Count - 1];
    }

    /// <summary>
    /// Npcgrp <c>sound_random</c> (0–100): percent chance the idle ambient notify may play this crossing.
    /// </summary>
    public static bool PassesNpcgrpSoundRandom(int soundRandomPercent, Func<int, int, int> range) =>
        AnimNotifyChance.ShouldFire(soundRandomPercent, range);
}