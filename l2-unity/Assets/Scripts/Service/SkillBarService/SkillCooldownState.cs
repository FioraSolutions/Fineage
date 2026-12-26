using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared, clock-driven skill reuse timeline for every cooldown overlay (ShortcutWnd slots and the
/// MagicSkillWnd / SkillListWindow slots). Stores when each reuse started and ends, so any slot can
/// compute the exact sweep frame from the clock at paint time instead of replaying a coroutine.
/// Survives shortcut page switches, slot rebuilds, closing/reopening the skill window and relog.
/// </summary>
public static class SkillCooldownState
{
    struct Entry
    {
        public float StartTime;
        public float EndTime;
        public float TotalSeconds;
    }

    static readonly Dictionary<(int type, int id), Entry> Entries = new Dictionary<(int, int), Entry>();

    static Func<float> _clock = () => Time.realtimeSinceStartup;

    /// <summary>Injectable clock (seconds). EditMode tests replace it with a fake clock.</summary>
    public static Func<float> Clock
    {
        get { return _clock; }
        set { _clock = value ?? (() => Time.realtimeSinceStartup); }
    }

    public static float Now => _clock();

    public static int ActiveCount => Entries.Count;

    static readonly List<(int type, int id)> ExpiredScratch = new List<(int, int)>();
    static int _lastPruneFrame = -1;

    /// <summary>
    /// Drops finished reuses. Called once per frame by the cooldown windows, so a skill that is not in any
    /// visible slot cannot keep <see cref="ActiveCount"/> above zero and force repaints forever.
    /// </summary>
    public static void PruneExpiredOncePerFrame()
    {
        int frame = Time.frameCount;
        if (frame == _lastPruneFrame && Application.isPlaying)
            return;
        _lastPruneFrame = frame;
        PruneExpired(Now);
    }

    public static void PruneExpired(float now)
    {
        ExpiredScratch.Clear();
        foreach (var kv in Entries)
        {
            if (now >= kv.Value.EndTime || kv.Value.TotalSeconds <= 0f)
                ExpiredScratch.Add(kv.Key);
        }
        for (int i = 0; i < ExpiredScratch.Count; i++)
            Entries.Remove(ExpiredScratch[i]);
        ExpiredScratch.Clear();
    }

    /// <summary>Starts (or restarts) the reuse of a shortcut entry for <paramref name="durationMs"/> from now.</summary>
    public static void Begin(int shortcutType, int id, float durationMs)
    {
        Begin(shortcutType, id, durationMs, Now);
    }

    public static void Begin(int shortcutType, int id, float durationMs, float now)
    {
        if (durationMs <= 0f)
        {
            Entries.Remove((shortcutType, id));
            return;
        }

        float total = durationMs / 1000f;
        Entries[(shortcutType, id)] = new Entry
        {
            StartTime = now,
            EndTime = now + total,
            TotalSeconds = total,
        };
    }

    /// <summary>
    /// Restores a reuse that is already running (SkillList after relog carries only the remaining time).
    /// Keeps the known total when this reuse was already tracked; otherwise uses
    /// <paramref name="totalMs"/> (skillgrp reuse_delay) and never less than the remaining time.
    /// </summary>
    public static void Restore(int shortcutType, int id, float remainingMs, float totalMs)
    {
        Restore(shortcutType, id, remainingMs, totalMs, Now);
    }

    public static void Restore(int shortcutType, int id, float remainingMs, float totalMs, float now)
    {
        if (remainingMs <= 0f)
        {
            Entries.Remove((shortcutType, id));
            return;
        }

        float remaining = remainingMs / 1000f;
        float total = totalMs / 1000f;
        if (Entries.TryGetValue((shortcutType, id), out Entry known) && known.EndTime > now)
            total = known.TotalSeconds;
        total = Mathf.Max(total, remaining);

        Entries[(shortcutType, id)] = new Entry
        {
            StartTime = now + remaining - total,
            EndTime = now + remaining,
            TotalSeconds = total,
        };
    }

    /// <summary>Reuse cancelled or reset early: the overlay disappears on the next paint.</summary>
    public static void Cancel(int shortcutType, int id)
    {
        Entries.Remove((shortcutType, id));
    }

    public static void Clear()
    {
        Entries.Clear();
    }

    /// <summary>
    /// Elapsed fraction of the reuse in [0, 1) at <paramref name="now"/>. False when the entry has no
    /// active reuse (never started, finished or cancelled); finished entries are dropped.
    /// </summary>
    public static bool TryGetProgress(int shortcutType, int id, float now, out float progress)
    {
        progress = 0f;
        var key = (shortcutType, id);
        if (!Entries.TryGetValue(key, out Entry entry))
            return false;

        if (now >= entry.EndTime || entry.TotalSeconds <= 0f)
        {
            Entries.Remove(key);
            return false;
        }

        progress = Mathf.Clamp01((now - entry.StartTime) / entry.TotalSeconds);
        return true;
    }

    public static bool TryGetTotalSeconds(int shortcutType, int id, out float totalSeconds)
    {
        if (Entries.TryGetValue((shortcutType, id), out Entry entry))
        {
            totalSeconds = entry.TotalSeconds;
            return true;
        }
        totalSeconds = 0f;
        return false;
    }
}
