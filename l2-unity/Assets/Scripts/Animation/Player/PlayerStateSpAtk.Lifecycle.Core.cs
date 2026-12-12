using UnityEngine;

public partial class PlayerStateSpAtk : StateMachineBehaviour
{
    public static bool TryEstimateWallDuration(
        Animator animator,
        string spatkAnimName,
        int serverHitTimeMs,
        out float wallDurationSeconds,
        out string debugMotionName)
    {
        wallDurationSeconds = -1f;
        debugMotionName = null;
        if (animator == null || serverHitTimeMs <= 0)
        {
            return false;
        }

        if (!TryResolveBehaviour(animator, spatkAnimName, out PlayerStateSpAtk behaviour) || behaviour == null)
        {
            return false;
        }

        debugMotionName = behaviour.motionName;
        float clipLength = AnimationDataCache.GetOverrideLength(animator, behaviour.motionName);

        // Buff gesture: no hit window to sync to, but it still has to end with the server cast.
        // Same fit as the SpAtk SMB applies on enter (see PlayerStateSpAtk.OnStateEnter), so the
        // FX lifetime follows the gesture that is actually on screen.
        if (IsSpAtk06Gesture(behaviour.motionName))
        {
            if (!(clipLength > 0f))
            {
                Debug.LogError(
                    "[SpAtkSpeed] gesture '" + behaviour.motionName + "' spatk='" + spatkAnimName +
                    "' has no clip length (AnimationDataCache.GetOverrideLength=" + clipLength + ")");
                return false;
            }

            if (!SpAtkSpeedMath.TryGesture(serverHitTimeMs, clipLength, out float gestureSeconds, out _))
            {
                return false;
            }

            wallDurationSeconds = gestureSeconds;
            return wallDurationSeconds > 0f;
        }

        float startHit = AnimationDataCache.GetEventTimeByName(animator, behaviour.motionName, behaviour.eventStartHitName);
        float endHit = AnimationDataCache.GetEventTimeByName(animator, behaviour.motionName, behaviour.eventEndHitName);
        float hitWindowCenter = (startHit + endHit) * 0.5f;
        if (hitWindowCenter <= 0.01f)
        {
            return false;
        }

        float linearSpeed = SpAtkSpeedMath.HitWindowSpeed(hitWindowCenter, serverHitTimeMs);
        if (!SpAtkSpeedMath.TryWallSeconds(clipLength, linearSpeed, out wallDurationSeconds))
        {
            wallDurationSeconds = -1f;
            Debug.LogError(
                "[SpAtkSpeed] no wall time for motion '" + behaviour.motionName + "' spatk='" + spatkAnimName +
                "' clipLength=" + clipLength + " linearSpeed=" + linearSpeed + " serverHitMs=" + serverHitTimeMs +
                " (clip length from AnimationDataCache.GetOverrideLength must be > 0)");
            return false;
        }

        return true;
    }
}
