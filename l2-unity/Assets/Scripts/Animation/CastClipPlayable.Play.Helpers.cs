using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine;

public sealed partial class CastClipPlayable
{
    public void Stop(float blendOutSeconds = 0f, CastClipExitReason reason = CastClipExitReason.Cancelled)
    {
        _heldSince = -1f;
        LastExitReason = reason;
        MagicGaitTrace.EventId(_objectId, "CastClip.Stop",
            "finishName=" + _finishName + " finalShot=" + _finalShot + " reason=" + reason + " blendOut=" + blendOutSeconds.ToString("F3"));

        if (!_ready)
        {
            FinishStopImmediate();
            return;
        }

        if (blendOutSeconds > 0.0001f && _pendingDeactivate && _blendDuration > 0f && _blendTo1 <= 0.01f)
            return;

        if (blendOutSeconds > 0.0001f && _mixer.IsValid())
        {
            _pendingDeactivate = true;
            BeginMixerBlend(1f, 0f, blendOutSeconds);
            return;
        }

        FinishStopImmediate();
    }

    void VerifyAnimatorPlayableLayerSync()
    {
        if (!_controllerPlayable.IsValid() || !AnimatorNonTriggerParameters.CanSample(_animator))
            return;

        AnimatorStateInfo aCur = _animator.GetCurrentAnimatorStateInfo(0);
        AnimatorStateInfo pCur = _controllerPlayable.GetCurrentAnimatorStateInfo(0);
        bool aTrans = _animator.IsInTransition(0);
        bool pTrans = _controllerPlayable.IsInTransition(0);

        if (aCur.fullPathHash == pCur.fullPathHash
            && Mathf.Approximately(aCur.normalizedTime, pCur.normalizedTime)
            && aTrans == pTrans)
        {
            if (aTrans)
            {
                AnimatorStateInfo aNext = _animator.GetNextAnimatorStateInfo(0);
                AnimatorStateInfo pNext = _controllerPlayable.GetNextAnimatorStateInfo(0);
                if (aNext.fullPathHash == pNext.fullPathHash)
                    return;
            }
            else
            {
                return;
            }
        }

        string owner = _owner != null ? _owner.name : "(no owner)";
        Debug.LogError(
            "[MotionPipeline] Animator/graph layer-0 mismatch on " + owner
            + " animCur=" + aCur.fullPathHash + "@" + aCur.normalizedTime.ToString("F3")
            + " graphCur=" + pCur.fullPathHash + "@" + pCur.normalizedTime.ToString("F3")
            + " animTrans=" + aTrans + " graphTrans=" + pTrans);
    }
}