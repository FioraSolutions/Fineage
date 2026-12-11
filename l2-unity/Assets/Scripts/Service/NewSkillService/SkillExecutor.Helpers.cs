using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

public partial class SkillExecutor : MonoBehaviour
{
    public async Task ExecuteSkill(Entity entity , AnimationCombo animationCombo , AnimationEventsBase actions)
    {
        if (entity == null || animationCombo == null) return;
        int objectId = entity.Identity.Id;


        // _emitter.SetupActions(actions);

        string[] cycle = animationCombo.GetAnimCycle();
        await _animRunner.StartRun(cycle, objectId, Animations, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
    }

    public async Task ExecuteSkillOverride(Skillgrp skill, Entity entity, AnimationCombo animationCombo, AnimationEventsBase actions)
    {
        if (entity == null || animationCombo == null) return;
        int objectId = entity.Identity.Id;

        if (skill != null)
        {
            MagicCastData cast = entity.GetMagicCastData();
            ShotOrbDebug.Log(
                "[ShotOrb] ExecuteOverride PlayEffect skill=" + skill.Id +
                " entity=" + entity.name +
                " cast=" + (cast != null) +
                " shoot=" + (cast != null ? cast.serverTimeToShoot.ToString("0.###") : "-") +
                " targetId=" + (cast != null ? cast.TargetObjectId.ToString() : "-"));
            SkillVisualEffectDispatch.PlayFromSkill(entity, skill, cast, animationCombo);
        }

        string[] cycle = animationCombo.GetAnimCycle();
        SkillAnimationRunner.Trace = skill != null && skill.Id == 2046;
        if (SkillAnimationRunner.Trace)
        {
            Debug.Log(
                "[SUMMON_ANIM] ExecuteOverride objectId=" + objectId +
                " anim=" + skill.Animation +
                " isMagic=" + skill.IsMagic +
                " hitGrp=" + skill.HitTime +
                " cycle=" + (cycle == null ? "null" : string.Join(",", cycle)) +
                " runner=" + (_animRunner != null) +
                " animations=" + (Animations != null));
        }
        await _animRunner.StartRunOverride(cycle, objectId, Animations, (end, ownsTrack) => OnAllAnimationFinish(actions, end, ownsTrack));
    }

    private void OnAllAnimationFinish(AnimationEventsBase actions, SkillRunEnd end, bool ownsTrack)
    {
        OnAllAnimationFinished?.Invoke(actions, end, ownsTrack);
    }
}
