using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

public partial class SkillExecutor : MonoBehaviour
{
    [Inject] IAnimationManager _animations;
    [Inject] EffectManager _effects;
    private SkillAnimationRunner _animRunner;

    private IAnimationManager Animations =>
        _animations != null ? _animations : ServicePacketServices.Animations;

    private EffectManager Effects =>
        _effects != null ? _effects : ServicePacketServices.Effects;

    public event Action OnSkillSequenceFinished;
    /// <summary>A skill run of this executor ended; the <see cref="SkillRunEnd"/> says how, and the bool whether that run still owned the pawn's track at its end.</summary>
    public event Action<AnimationEventsBase, SkillRunEnd, bool> OnAllAnimationFinished;
    [Obsolete("Use [Inject] / PacketServices instead")]
    public static SkillExecutor Instance { get; private set; }









}
