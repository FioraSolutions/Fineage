using System;
using System.Collections.Generic;
using UnityEngine;

public partial class BaseAnimationController : AnimationEventsBase, IAnimationController
{
    [SerializeField] protected Animator _animator;
    [SerializeField] protected bool _resetStateOnReceive = false;
    [SerializeField] protected float _spAtk01ClipLength = 1000;
    [SerializeField] protected Dictionary<string, float> _atkClipLengths;
    private string _lastAnimationVariableName;
    private float _lastAtkClipLength;
    private float _pAtkSpd;

    private readonly Dictionary<string, string> _base_motion = new Dictionary<string, string>(3);

    private const string BASE_MOTION_CAST_MID = "FDarkElf_m001_b.ao_CastMid_FDarkElf";
    private const string BASE_MOTION_END = "FDarkElf_m001_b.ao_CastEnd_FDarkElf";
    private const string BASE_MOTION_MAGIC_SHOOT = "FDarkElf_m000_b.ao_MagicShot_FDarkElf";

    private AnimatorOverrideController _overrideController;
    private CastClipPlayable _castPlayable;

    public bool IsCastClipActive => _castPlayable != null && _castPlayable.IsActive;

    internal float CastOverlayMixerWeight =>
        _castPlayable != null && _castPlayable.IsGraphAlive ? _castPlayable.OverlayClipMixerWeight : 0f;

    internal bool IsBlendingOut => _castPlayable != null && _castPlayable.IsBlendingOut;

#if UNITY_INCLUDE_TESTS
    internal int EditModeCrossFadeInFixedTimeCount { get; private set; }

    internal void EditModeResetCrossFadeCount() => EditModeCrossFadeInFixedTimeCount = 0;
#endif

    public bool IsMotionGraphBound => _castPlayable != null && _castPlayable.IsGraphAlive;
    private bool _castIdleSkip;
    private bool _hasObjectIdParameter;
    private int _objectIdParameterHash;

    // Дубли OnAnimationShoot на одном кадре (два ивента на клипе / два слоя) — в подписчики уходит один раз.
    private int _lastDuplicateShootFrame = int.MinValue;
    private string _lastDuplicateShootAnim;



}
