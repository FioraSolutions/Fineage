using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Where a skill-animation miss report goes. Production: the Unity console.</summary>
public interface ISkillAnimationMissSink
{
    void Error(string message);
}

/// <summary>The production sink: one <c>Debug.LogError</c> per report.</summary>
public sealed class UnityConsoleMissSink : ISkillAnimationMissSink
{
    public void Error(string message) => Debug.LogError(message);
}

/// <summary>
/// One-shot report log for skill-animation misses (a missing SpAtk take, a weapon-state fallback):
/// each (skill, body, take) miss is reported once per owner to its sink, not once per frame or cast.
/// The owner is the <see cref="AnimationManager"/> that resolves the phases, so the dedup lives and
/// dies with it — a fresh manager reports again; there is no global set to reset. The sink is a
/// required dependency: a consumer that wants to inspect the reports (a matrix test over thousands of
/// rows) passes its own, and nothing is routed around the console behind a flag.
/// </summary>
public sealed class SkillAnimationMissLog
{
    readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);
    readonly ISkillAnimationMissSink _sink;

    public SkillAnimationMissLog(ISkillAnimationMissSink sink)
    {
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
    }

    /// <summary>
    /// Sends the message to the sink the first time <paramref name="key"/> is reported; the message is
    /// built only then, so a repeated miss costs one set lookup.
    /// </summary>
    public void Report(string key, Func<string> buildMessage)
    {
        if (_reported.Add(key))
            _sink.Error(buildMessage());
    }
}
