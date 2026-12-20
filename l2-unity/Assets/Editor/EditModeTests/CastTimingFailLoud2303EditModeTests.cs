using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2303: SpAtk hit gate state must not linger unused; cast-timing paths on V2 composites and CastClip must
/// throw when cast data is missing instead of substituting zero delays.
/// </summary>
public sealed class CastTimingFailLoud2303EditModeTests
{
    const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

    static string ScriptsPath(params string[] parts) =>
        Path.Combine(Application.dataPath, Path.Combine(parts));

    static string ReadScripts(params string[] parts) => File.ReadAllText(ScriptsPath(parts));

    [Test]
    public void PlayerStateSpAtk_has_no_dead_hit_executed_or_server_hit_time_state()
    {
        foreach (string file in new[]
                 {
                     "Scripts/Animation/Player/PlayerStateSpAtk.cs",
                     "Scripts/Animation/Player/PlayerStateSpAtk.Combat.cs",
                     "Scripts/Animation/Player/PlayerStateSpAtk.Lifecycle.Helpers.cs",
                 })
        {
            string source = ReadScripts(file);
            StringAssert.DoesNotContain("_hitExecuted", source, file);
            StringAssert.DoesNotContain("_serverHitTime", source, file);
        }
    }

    [Test]
    public void EntityActionSkill_RequireCastData_throws_when_caster_pawn_is_missing()
    {
        const int objectId = 902303;

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => EntityActionSkill.RequireCastData(objectId, "CastTimingFailLoud2303EditModeTests"));

        StringAssert.Contains("objectId=" + objectId, ex.Message);
        StringAssert.Contains("skillId=0", ex.Message);
    }

    [Test]
    public void CompositeEffectV2_FallbackShootDelay_throws_when_cast_data_is_missing()
    {
        GameObject go = new GameObject("CompositeEffectV2_FallbackShootDelay");
        CompositeEffectV2 effect = go.AddComponent<CompositeEffectV2>();
        try
        {
            MethodInfo method = typeof(CompositeEffectV2).GetMethod("FallbackShootDelay", InstanceNonPublic);
            Assert.IsNotNull(method, "FallbackShootDelay must remain on CompositeEffectV2 for this guard");

            TargetInvocationException wrapper = Assert.Throws<TargetInvocationException>(() => method.Invoke(effect, null));
            Assert.IsInstanceOf<InvalidOperationException>(wrapper.InnerException);
            StringAssert.Contains("missing cast data", wrapper.InnerException.Message);
            StringAssert.Contains("FallbackShootDelay", wrapper.InnerException.Message);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void CompositeEffectV2_FallbackShootDelay_does_not_return_zero_when_cast_data_is_null()
    {
        string source = ReadScripts(
            "Scripts/Rendering/Effects/V2/Composite/CompositeEffectV2.Routines.Helpers.cs");
        StringAssert.DoesNotContain("if (_castData == null)\n            return 0f", source);
        StringAssert.Contains("RequireCastData(nameof(FallbackShootDelay))", source);
    }

    [Test]
    public void CastClipPlayable_TryPlay_resolves_cast_data_through_RequireCastData()
    {
        string source = ReadScripts("Scripts/Animation/CastClipPlayable.Play.Core.cs");
        StringAssert.Contains("EntityActionSkill.RequireCastData(_objectId", source);
        StringAssert.DoesNotContain("_castData != null ? _castData.SkillId : 0", source);
    }
}