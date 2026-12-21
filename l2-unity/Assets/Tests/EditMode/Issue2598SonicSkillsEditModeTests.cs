using NUnit.Framework;

/// <summary>
/// Fixes #2598: skill orb fly time must reach Mobius HitTime when launched early (Sonic Storm).
/// </summary>
public sealed class Issue2598SonicSkillsEditModeTests
{
    [Test]
    public void Skill_projectile_fly_time_is_clamped_to_server_hit_wall()
    {
        float castStart = 10f;
        float hitTime = 1.596f;
        float now = 10.05f;
        float distanceFly = 0.45f;

        float clamped = ProjectileFlightTimeCalculator.ClampFlyTimeToServerHit(distanceFly, castStart, hitTime, now);
        Assert.GreaterOrEqual(clamped, (castStart + hitTime) - now - 0.001f,
            "early launch must not land before Mobius HitTime");
        Assert.Greater(clamped, distanceFly);
    }
}