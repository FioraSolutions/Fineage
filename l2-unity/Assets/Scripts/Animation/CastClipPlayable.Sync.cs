using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public sealed partial class CastClipPlayable
{
    internal bool TryGetVisibleLayerState(int layer, out VisibleLayerState state)
    {
        state = default;
        if (!IsGraphAlive)
            return false;
        AnimatorStateInfo current = _controllerPlayable.GetCurrentAnimatorStateInfo(layer);
        bool trans = _controllerPlayable.IsInTransition(layer);
        AnimatorStateInfo next = trans ? _controllerPlayable.GetNextAnimatorStateInfo(layer) : default;
        state = new VisibleLayerState(current, trans, next);
        return true;
    }

    /// <summary>
    /// The motion graph renders the pawn, and its <see cref="AnimatorControllerPlayable"/> keeps the controller it was
    /// created with. After <see cref="Animator.runtimeAnimatorController"/> is swapped (social clip override, NPC
    /// locomotion override) the graph must be rebuilt on the new controller, or it keeps playing the old override
    /// (every social gesture showed the default social01 clip, Social_victory).
    /// Mixer weights (cast overlay, blend-out) and the controller speed (petrify = 0) are carried over.
    /// </summary>
    public void SyncControllerFromAnimator(MotionSnapshot snapshot)
    {
        if (!IsGraphAlive)
            return;
        if (!snapshot.IsValid)
        {
            string owner = _owner != null ? _owner.name : "(no owner)";
            Debug.LogError(
                "[MotionPipeline] SyncControllerFromAnimator: invalid MotionSnapshot on " + owner
                + " — graph controller playable not rebuilt.");
            return;
        }

        AnimatorControllerPlayable old = _controllerPlayable;
        double speed = old.GetSpeed();

        AnimatorControllerPlayable next = AnimatorControllerPlayable.Create(_graph, _animator.runtimeAnimatorController);
        _mixer.DisconnectInput(0);
        _graph.Connect(next, 0, _mixer, 0);
        _controllerPlayable = next;

        ApplyMixerWeights(_mixerWeight0, _mixerWeight1);
        snapshot.ApplyTo(_controllerPlayable, _graph, _owner);
        SetControllerSpeed((float)speed);
        ApplyFrozenPlayableSpeeds();
        VerifyAnimatorPlayableLayerSync();

        if (old.IsValid())
            _graph.DestroyPlayable(old);
    }

#if UNITY_INCLUDE_TESTS
    internal AnimatorControllerPlayable EditModeControllerPlayable => _controllerPlayable;
    internal float EditModeMixerWeight0 => _mixer.IsValid() ? _mixer.GetInputWeight(0) : -1f;
    internal float EditModeMixerWeight1 => _mixer.IsValid() ? _mixer.GetInputWeight(1) : -1f;
#endif
}