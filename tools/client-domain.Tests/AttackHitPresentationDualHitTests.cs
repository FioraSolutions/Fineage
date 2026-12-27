using Fineage.Net.Contract;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public sealed class AttackHitPresentationDualHitTests
{
    [Fact]
    public void Dual_attack_extra_hits_build_two_presentation_rows()
    {
        Hit[] rows = AttackHitListBuild.FromAttackState(
            42,
            9,
            0x10,
            new[] { new AttackHitNet { Damage = 11, Flags = 0x20 } });

        Assert.Equal(2, rows.Length);
        Assert.Equal(42, rows[0].TargetId);
        Assert.Equal(42, rows[1].TargetId);
        Assert.Equal(9, rows[0].Damage);
        Assert.True(rows[0].hasSoulshot());
        Assert.Equal(11, rows[1].Damage);
        Assert.True(rows[1].isCrit());
    }

    [Fact]
    public void Dual_attack_extra_hits_plan_two_shots_at_quarter_and_half()
    {
        Hit[] rows = AttackHitListBuild.FromAttackState(
            42,
            9,
            0x10,
            new[] { new AttackHitNet { Damage = 0, Flags = 0x80 } });
        AttackHitShotPlan plan = AttackHitShotPlan.FromHits(rows);
        Assert.Equal(2, plan.ShotCount);
        Assert.Equal(0.25, AttackHitWireRows.HitCycleFraction(plan.RowShotIndex[0], plan.ShotCount), 3);
        Assert.Equal(0.50, AttackHitWireRows.HitCycleFraction(plan.RowShotIndex[1], plan.ShotCount), 3);
    }

    [Fact]
    public void Dual_attack_second_hit_crit_is_its_own_row()
    {
        Hit[] rows = AttackHitListBuild.FromAttackState(
            1,
            4,
            0,
            new[] { new AttackHitNet { Damage = 7, Flags = 0x20 } });
        Assert.Equal(7, rows[1].Damage);
        Assert.True(rows[1].isCrit());
        AttackHitShotPlan plan = AttackHitShotPlan.FromHits(rows);
        Assert.Equal(2, plan.ShotCount);
    }
}