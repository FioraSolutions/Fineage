using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine;

public sealed partial class CastClipPlayable
{
    public void Dispose()
    {
        _active = false;
        _finished = true;
        _ready = false;
        if (_graph.IsValid())
        {
            _graph.Destroy();
        }

        _clipPlayable = default;
        _controllerPlayable = default;
        _mixer = default;
        _scaleLock?.Dispose();
        _scaleLock = null;
        _owner = null;
        _animator = null;
        _clock = null;
    }

    /// <summary>
    /// Advances the motion graph by <paramref name="seconds"/> and then runs this playable's own
    /// frame step. Production reaches it every frame through <see cref="BaseAnimationController.Update"/>
    /// (the graph also auto-evaluates in GameTime mode); a caller that drives the graph by hand — a
    /// test, or a tool — gets exactly the same step through this one call.
    /// </summary>
    public void Evaluate(float seconds)
    {
        if (!_graph.IsValid())
            return;

        if (IsAbnormalMotionFrozen())
        {
            ApplyFrozenPlayableSpeeds();
            seconds = 0f;
        }

        if (seconds > 0f)
            _graph.Evaluate(seconds);
        Tick(seconds);
        while (seconds > 0f && _blendDuration > 0f)
        {
            AdvanceMixerBlend(seconds);
        }
    }
}
