using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    public void Bind(BaseAnimationController owner, Animator animator)
    {
        Dispose();
        _owner = owner;
        _animator = animator;
        if (owner == null || animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        if (animator.avatar == null || !animator.avatar.isValid)
        {
            Debug.LogError(
                "[MotionPipeline] Animator '" + animator.name
                + "' on pawn '" + owner.name + "' has no valid Avatar — call MotionGraphAvatar.Ensure on the bare pawn before gear and before Bind.");
            return;
        }

        if (!MotionGraphAvatar.HasRecordedRig(animator))
        {
            Debug.LogError(
                "[MotionPipeline] Animator '" + animator.name
                + "' on pawn '" + owner.name + "' has no recorded rig — call MotionGraphAvatar.Ensure on the bare pawn before equipping weapons.");
            return;
        }

        // Lost / detached rig bones must fail bind loudly before snapshot capture can no-op (#2307).
        MotionBoneScale.ValidateRecordedRigForBind(animator);

        if (!MotionSnapshot.TryCapture(animator, owner, out MotionSnapshot snap))
        {
            Debug.LogError(
                "[MotionPipeline] MotionSnapshot capture failed — cast graph not built for "
                + owner.name + " objectId=" + owner.ObjectId
                + " active=" + animator.isActiveAndEnabled
                + " enabled=" + animator.enabled
                + " initialized=" + animator.isInitialized
                + " controller=" + (animator.runtimeAnimatorController != null
                    ? animator.runtimeAnimatorController.name
                    : "(null)"));
            return;
        }

        bool couldSamplePreRebind = AnimatorNonTriggerParameters.CanSample(animator);
        if (couldSamplePreRebind)
            animator.Rebind();

        var boneHandles = new System.Collections.Generic.List<TransformStreamHandle>();
        var boneScales = new System.Collections.Generic.List<Vector3>();
        MotionBoneScale.BindBones(animator, boneHandles, boneScales);

        snap.ApplyTo(animator);

        _graph = PlayableGraph.Create(animator.name + ".CastClip");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        try
        {
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _controllerPlayable = AnimatorControllerPlayable.Create(_graph, animator.runtimeAnimatorController);
            _graph.Connect(_controllerPlayable, 0, _mixer, 0);
            _mixer.SetInputWeight(0, 1f);
            _mixer.SetInputWeight(1, 0f);

            _scaleLock = MotionBoneScale.Create(_graph, boneHandles, boneScales, animator.applyRootMotion);
            _graph.Connect(_mixer, 0, _scaleLock.Playable, 0);
            _scaleLock.Playable.SetInputWeight(0, 1f);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "CastClip", animator);
            output.SetSourcePlayable(_scaleLock.Playable);
            _graph.Play();
            _ready = true;
            snap.ApplyTo(_controllerPlayable, _graph, owner);
            ApplyFrozenPlayableSpeeds();
            VerifyAnimatorPlayableLayerSync();
        }
        catch
        {
            Dispose();
            throw;
        }
    }
}