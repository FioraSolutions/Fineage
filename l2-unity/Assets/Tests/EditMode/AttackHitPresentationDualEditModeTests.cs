using Fineage.Net.Contract;
using NUnit.Framework;

public sealed class AttackHitPresentationDualEditModeTests
{
    [Test]
    public void Attack_dto_with_extra_hits_counts_two_shots_on_one_target()
    {
        Hit[] rows = AttackHitPresentation.BuildHitListFromAttackState(
            targetId: 99,
            firstDamage: 4,
            firstFlags: 0,
            extra: new[] { new AttackHitNet { Damage = 7, Flags = 0x20 } });
        var dto = new AttackDto();
        dto.SetHitList(rows);

        Assert.AreEqual(2, AttackHitPresentation.CountHits(dto));
        Assert.AreEqual(99, AttackHitPresentation.ResolveHit(dto, 0).TargetId);
        Assert.AreEqual(99, AttackHitPresentation.ResolveHit(dto, 1).TargetId);
        Assert.AreEqual(4, AttackHitPresentation.ResolveHit(dto, 0).Damage);
        Assert.AreEqual(7, AttackHitPresentation.ResolveHit(dto, 1).Damage);
        Assert.IsTrue(AttackHitPresentation.ResolveHit(dto, 1).isCrit());

        AttackHitCue[] cues = AttackHitPresentation.PlanCues(dto);
        Assert.AreEqual(2, cues.Length);
        Assert.AreEqual(0.25f, cues[0].CycleFraction, 0.001f);
        Assert.AreEqual(0.5f, cues[1].CycleFraction, 0.001f);
    }
}