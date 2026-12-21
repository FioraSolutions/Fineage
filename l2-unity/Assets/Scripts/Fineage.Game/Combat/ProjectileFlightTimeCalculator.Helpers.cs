using UnityEngine;

public static partial class ProjectileFlightTimeCalculator
{
    public static float CalculateL2AccelFlightTimeSeconds(float distanceUnity)
    {
        return CalculateL2AccelFlightTimeSeconds(distanceUnity, 0f);
    }

    public static float CalculateL2AccelFlightTimeSeconds(float distanceUnity, float accelUnity)
    {
        if (distanceUnity <= 0f)
        {
            return 0.01f;
        }

        float accel = accelUnity > 0f ? accelUnity : L2ProjectileAccelUnityPerSec2;
        float flySec = Mathf.Sqrt((2f * distanceUnity) / accel);
        return Mathf.Max(flySec, 0.01f);
    }

    public static float CalculateL2ArrowFlightTimeIfConstantSpeed(float distanceUnity)
    {
        if (distanceUnity <= 0f)
        {
            return 0.01f;
        }

        return Mathf.Max(distanceUnity / L2ArrowSpeedUnityPerSec, 0.01f);
    }

    public static float CalculateL2AccelJourneyProgress(float elapsedSec, float flyTimeSec)
    {
        float t = Mathf.Clamp01(elapsedSec / Mathf.Max(flyTimeSec, 0.01f));
        return t * t;
    }

    public static float CalculateL2SkillJourneyProgress(float elapsedSec, float flyTimeSec)
    {
        return CalculateL2AccelJourneyProgress(elapsedSec, flyTimeSec);
    }

    /// <summary>
    /// Mobius hit time is wall-clock from cast start. A skill orb launched before that moment (early AnimationShoot) must not
    /// land sooner than <paramref name="hitTimeSeconds"/> — stretch fly time so impact SFX / explode align with HitTime, after RELEASE.
    /// </summary>
    public static float ClampFlyTimeToServerHit(float flightSeconds, float castStartTime, float hitTimeSeconds, float now)
    {
        if (hitTimeSeconds <= 0.0001f || castStartTime <= 0f)
        {
            return flightSeconds;
        }

        float remaining = (castStartTime + hitTimeSeconds) - now;
        if (remaining <= 0.0001f)
        {
            return flightSeconds;
        }

        return Mathf.Max(flightSeconds, remaining);
    }
}
