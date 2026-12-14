using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2231: the wire MagicSkillUse carries the caster's and the target's world position (Mobius MagicSkillUse.writeImpl,
/// MagicSkillUse.java:73-75 caster getX/Y/Z, :86-88 target getX/Y/Z). EntityActionSkill.Enter snaps a non-local caster to
/// <see cref="MagicSkillUseDto.AttackerPos"/>, so a DTO that never got it put the pawn at the world origin.
/// </summary>
public sealed class MagicSkillUsePositionsEditModeTests
{
    /// <summary>MagicSkillUseDto.InitFromNet classifies every cast from the production skillgrp table and refuses to run without it.</summary>
    [OneTimeSetUp]
    public void BindProductionSkillgrp() => EditModeSkillgrp.Bind();

    static MagicSkillUseNetMsg Wire() => new MagicSkillUseNetMsg
    {
        CasterObjectId = 268_435_501,
        TargetObjectId = 268_435_777,
        SkillId = 1177,
        SkillLevel = 1,
        HitTimeMs = 900,
        CastTimeMs = 1200,
        ReuseDelayMs = 3000,
        CasterX = 83_400,
        CasterY = 53_200,
        CasterZ = -3_100,
        TargetX = 83_700,
        TargetY = 53_900,
        TargetZ = -3_050
    };

    [Test]
    public void FromNet_carries_the_caster_and_target_positions_in_unity_space()
    {
        MagicSkillUseDto dto = MagicSkillUseDto.FromNet(Wire());

        Vector3 caster = VectorUtils.ConvertPosToUnity(new Vector3(83_400, 53_200, -3_100));
        Vector3 target = VectorUtils.ConvertPosToUnity(new Vector3(83_700, 53_900, -3_050));
        Assert.AreNotEqual(Vector3.zero, dto.AttackerPos, "the caster position must come from the wire, not the origin");
        Assert.AreEqual(0f, Vector3.Distance(caster, dto.AttackerPos), 1e-4f, "caster position");
        Assert.AreEqual(0f, Vector3.Distance(target, dto.TargetPos), 1e-4f, "target position");
    }

    [Test]
    public void FromNet_keeps_the_rest_of_the_cast()
    {
        MagicSkillUseDto dto = MagicSkillUseDto.FromNet(Wire());

        Assert.AreEqual(268_435_501, dto.AttackerObjId);
        Assert.AreEqual(268_435_777, dto.TargetId);
        Assert.AreEqual(1177, dto.SkillId);
        Assert.AreEqual(900, dto.HitTime);
        Assert.AreEqual(1200, dto.CastTime);
        Assert.AreEqual(3000, dto.Reusedelay);
    }
}
