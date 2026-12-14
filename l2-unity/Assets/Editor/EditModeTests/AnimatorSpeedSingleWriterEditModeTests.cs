using System.Linq;
using System.Reflection.Emit;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2226 5b S6: a root <see cref="Animator.speed"/> has one writer, <see cref="AnimPlayback.SetAnimatorSpeed(Animator, float)"/>
/// (set) and its <c>RestoreAnimatorSpeed</c> overloads (restore). Reads the compiled IL of every game method (the scan of
/// <see cref="CastDataSingleWriterEditModeTests"/>, same limits: reflection and assemblies outside Assembly-CSharp / Fineage.*
/// are not seen), so a variable named anything, a property chain or a lambda that calls <c>Animator.set_speed</c> is caught,
/// not just text spelled <c>animator.speed =</c>.
/// </summary>
public sealed class AnimatorSpeedSingleWriterEditModeTests
{
    [Test]
    public void Animator_speed_is_written_only_by_AnimPlayback_SetAnimatorSpeed()
    {
        string[] writers = CastDataSingleWriterEditModeTests.Refs()
            .Where(r => (r.op == OpCodes.Call || r.op == OpCodes.Callvirt)
                        && r.target is System.Reflection.MethodInfo m
                        && m.DeclaringType == typeof(Animator)
                        && m.Name == "set_speed")
            .Select(r => CastDataSingleWriterEditModeTests.OwnerOf(r.method) + " (" + CastDataSingleWriterEditModeTests.Locate(CastDataSingleWriterEditModeTests.OwnerOf(r.method)) + ")")
            .Distinct()
            .OrderBy(x => x, System.StringComparer.Ordinal)
            .ToArray();

        string[] foreign = writers.Where(w => !w.StartsWith("AnimPlayback.SetAnimatorSpeed ", System.StringComparison.Ordinal)).ToArray();
        Assert.That(foreign, Is.Empty,
            "Animator.speed is set only by AnimPlayback.SetAnimatorSpeed; route these through it (AnimPlayback.RestoreAnimatorSpeed for 'back to 1'):\n  "
            + string.Join("\n  ", foreign));
        Assert.That(writers.Length, Is.EqualTo(1), "the guard must see the one owner write (else it scans nothing): " + string.Join("; ", writers));
    }
}
