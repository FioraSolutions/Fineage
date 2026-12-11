using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Threading.Tasks;
using UnityEngine;

public interface IAnimationManager : IAnimationRoster
{
    public void RegisterController(int objectId, IAnimationController controller, ILocomotionActor actor);
    public void UnregisterController(int objectId);
    IAnimationController GetRegisteredController(int objectId);

    void PlayAnimation(int objectId , string animationName , bool disableTriggerAfterStart);
    public void PlayAnimationTrigger(int objectId , string triggerName);

    /// <returns>
    /// true = this phase is done (clip finished, or a take the original client never authored for
    /// this body/weapon: the miss is logged and the cast channel is released at once, nothing is
    /// awaited); false = superseded by a newer cast (do not IDLE/WAIT_RETURN).
    /// </returns>
    Task<bool> AsyncPlayAnimationTrigger(int objectId, string animationName);
    /// <returns>true = clip finished; false = superseded by a newer cast (do not IDLE/WAIT_RETURN).</returns>
    Task<bool> AsyncPlayAnimationRaceOverrides(int objectId, string tiggerName , string overrideAnimationName);
    /// <returns>true = finish event received; false = superseded by a newer cast.</returns>
    Task<bool> AsyncAwaitOverrideAnimationFinish(int objectId, string expectedFinishName);

    /// <summary>
    /// SMB magic phase end — completes runner await without clip OnAnimationComplete.
    /// </summary>
    void NotifyMagicPhaseFinished(int objectId, string phaseName);

    public float[] GetOverrideClipsDurations(int objectId, string[] cycle);
    public float GetOverrideEventTimeByName(int objectId, string[] cycle , string eventName);
    void PlayOriginalAnimation(int objectId , string animationName);
    string GetCurrentAnimationName(int objectId);
    string GetLastAnimationName(int objectId);
    void StopCurrentAnimation(int objectId , string paramName , string runName = "");
    /// <summary>Npc_Basic / Monster_Basic bare-state playback (npc + monster).</summary>
    void PlayCreatureAnimation(int objectId, string animationName);
    void PlayCreatureAnimation(int objectId, string animationName, float? fixedDuration);
    void StopCreatureCurrentAnimation(int objectId, string animationName);

    [System.Obsolete("Use PlayCreatureAnimation")]
    void PlayMonsterAnimation(int objectId, string animationName);
    [System.Obsolete("Use PlayCreatureAnimation")]
    void PlayMonsterAnimation(int objectId, string animationName, float? fixedDuration);
    [System.Obsolete("Use StopCreatureCurrentAnimation")]
    void StopMonsterCurrentAnimation(int objectId, string animationName);
    Dictionary<string, float> PlayerGetAllFloat(int objectId);
    void PlayerSetAllFloat(int objectId , Dictionary<string, float> floatValues);
    public AnimationEventsBase  GetAnimationEvents(int objectId);
    public void SetSpTimeAtk(int objectId , int timeAtk);
    public void ResetPlayerAnimatorSpeed(int objectId, float speed = 1f);
    float ApplyLinearMeleePAtkSpeed(int objectId, string animName, float clipLengthSec);
    void SetPAtkSpeed(int objectId, float patkspd);
    /// <summary>
    /// Play a clip on the shared motion graph. Bone scale stays at the bind pose captured when the graph binds.
    /// </summary>
    void PlayMotionClip(IAnimationController controller, AnimationClip clip);
    /// <summary>Raw animator state (death/rebirth/etc). Prefer <see cref="PlayGesture"/> for social/pickup.</summary>
    float PlayExactAnimatorState(int objectId, string stateName, bool snapToEnd = false);

    bool TryPlayExactAnimatorState(int objectId, string stateName, out float duration);
    /// <summary>Gesture channel (<see cref="AnimPlayback"/>): pickup, social — authored timing, not run/atk speed.</summary>
    float PlayGesture(int objectId, string stateName);
}

