using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// <see cref="ExecuteAlways"/> is required so <see cref="OnDisable"/> runs when a pooled pawn is
/// deactivated in the Editor / EditMode (otherwise only play-mode disable callbacks fire).
/// </summary>
[DisallowMultipleComponent]
[ExecuteAlways]
public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    const float BigHeadScaleMultiplier = 2.0f;
    const float BigBodyScaleMultiplier = 1.35f;

    Entity _entity;
    AbnormalPoseKind _pose;
    AbnormalAveFlags _flags;
    uint _loggedUnknownNormalBits;
    uint _loggedUnknownSpecialBits;

    readonly Dictionary<AbnormalAveFlags, GameObject> _activeFx = new Dictionary<AbnormalAveFlags, GameObject>();
    EntityStunStars _stunFx;

    bool _animFrozen;
    Animator _frozenAnimator;
    BaseAnimationController _motionController;
    float _speedBeforeFreeze = 1f;

    bool _hasActiveTint;
    Color _activeTintColor;
    readonly List<Color> _rendererColors = new List<Color>();
    readonly List<Renderer> _tintedRenderers = new List<Renderer>();

    bool _bigHeadApplied;
    Transform _bigHeadBone;
    Vector3 _bigHeadOriginalScale = Vector3.one;

    bool _bigBodyApplied;
    Vector3 _bigBodyOriginalScale = Vector3.one;

    // Official AActor::SetAlphaTexModifier(~128) for AVE_STEALTH / semi-invisible.
    const byte StealthAlphaByte = 128;
    readonly L2ActorFade _stealthFade = new L2ActorFade();
    bool _stealthed;
    Renderer[] _stealthRenderers;
    Material[][] _stealthInstances;
    Material[][] _stealthShared;

    public AbnormalAveFlags ActiveFlags => _flags;
    public AbnormalPoseKind ActivePose => _pose;
    public int ActiveFxCount => _activeFx.Count + (_stunFx != null ? 1 : 0);
    public bool IsAnimFrozen => _animFrozen;
    public bool IsTinted => _hasActiveTint;
    public bool IsStealthed => _stealthed;
    public bool IsBigHeadApplied => _bigHeadApplied;
    public bool IsBigBodyApplied => _bigBodyApplied;

    void OnDisable() => ClearAllVisuals();
    void OnDestroy() => ClearAllVisuals();
}
