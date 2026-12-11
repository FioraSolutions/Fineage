using System;
using System.Collections.Generic;

/// <summary>
/// One-shot report log for skill-animation misses (a missing SpAtk take, a weapon-state fallback):
/// each (skill, body, take) miss is a <c>LogError</c> once per owner, not once per frame or cast.
/// The owner is the <see cref="AnimationManager"/> that resolves the phases, so the dedup lives and
/// dies with it — a fresh manager reports again; there is no global set to reset.
/// </summary>
public sealed class SkillAnimationMissLog
{
    readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>True the first time <paramref name="key"/> is reported by this owner.</summary>
    public bool FirstReport(string key) => _reported.Add(key);
}
