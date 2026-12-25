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

    sealed class ActiveFxEntry
    {
        public GameObject GameObject;
        public BaseEffect BaseEffect;
        public AbnormalVisualDescriptor Descriptor;
        public Transform AttachedBone;
        public Vector3 BaseLocalOffset;
        public float BaseScale = 1f;
        public float PeriodicTimer;
        public int BurstCount;
        /// <summary>Accumulated UE2 bRotEmitter spin (identity when the emitter does not rotate).</summary>
        public Quaternion EmitterRotation = Quaternion.identity;
        public Vector3 EmitterRotationDegreesPerSecond;
    }

    Entity _entity;
    AbnormalPoseKind _pose;
    AbnormalAveFlags _flags;
    uint _loggedUnknownNormalBits;
    uint _loggedUnknownSpecialBits;

    readonly Dictionary<AbnormalAveFlags, ActiveFxEntry> _activeFx = new Dictionary<AbnormalAveFlags, ActiveFxEntry>();
    readonly Dictionary<AbnormalAveFlags, ActiveFxEntry> _periodicPool = new Dictionary<AbnormalAveFlags, ActiveFxEntry>();
    readonly List<AbnormalAveFlags> _tickKeysScratch = new List<AbnormalAveFlags>();

    Transform _trackedEffectBone;
    SkinnedMeshRenderer _trackedPrimarySkinnedRenderer;
    int _trackedModelSignature;
    Mesh _trackedPrimarySharedMesh;
    int _cachedPrimaryInstanceId;
    bool _modelCacheValid;
    bool _hasTrackedEffectBone;
    bool _aliasAttachedToAliasBone;
    bool _aliasFacePreferredPending;
    float _unresolvedAliasRescanTimer;
    internal const float UnresolvedAliasRescanIntervalSeconds = 0.25f;
    bool _aliasWarnLogged;
    int _aliasWarnModelSignature;

    bool _animFrozen;
    Animator _frozenAnimator;
    BaseAnimationController _motionController;

    bool _hasActiveTint;
    Color _activeTintColor;
    readonly List<Color> _rendererColors = new List<Color>();
    readonly List<Renderer> _tintedRenderers = new List<Renderer>();

    bool _bigHeadApplied;
    Transform _bigHeadBone;
    Vector3 _bigHeadOriginalScale = Vector3.one;

    bool _bigBodyApplied;
    Vector3 _bigBodyOriginalScale = Vector3.one;

    // Official AActor::SetAlphaTexModifier for AVE_STEALTH / semi-invisible.
    const byte StealthAlphaByte = 128;
    readonly L2ActorFade _stealthFade = new L2ActorFade();
    bool _stealthed;
    Renderer[] _stealthRenderers;
    Material[][] _stealthInstances;
    Material[][] _stealthShared;

    public AbnormalAveFlags ActiveFlags => _flags;
    public AbnormalPoseKind ActivePose => _pose;
    public int ActiveFxCount => _activeFx.Count;
    public bool IsAnimFrozen => _animFrozen;
    public bool IsTinted => _hasActiveTint;
    public bool IsStealthed => _stealthed;
    public bool IsBigHeadApplied => _bigHeadApplied;
    public bool IsBigBodyApplied => _bigBodyApplied;

    public bool TryGetActiveFx(AbnormalAveFlags flag, out GameObject fx)
    {
        if (_activeFx.TryGetValue(flag, out ActiveFxEntry entry) && entry.GameObject != null)
        {
            fx = entry.GameObject;
            return true;
        }
        fx = null;
        return false;
    }

    public int GetPeriodicBurstCount(AbnormalAveFlags flag)
    {
        if (_activeFx.TryGetValue(flag, out ActiveFxEntry entry))
            return entry.BurstCount;
        if (_periodicPool.TryGetValue(flag, out ActiveFxEntry pooled))
            return pooled.BurstCount;
        return 0;
    }

    public float GetPeriodicTimer(AbnormalAveFlags flag)
    {
        return _activeFx.TryGetValue(flag, out ActiveFxEntry entry) ? entry.PeriodicTimer : 0f;
    }

    void OnDisable() => ClearAllVisuals();
    void OnDestroy()
    {
        ClearAllVisuals();
        DestroyPeriodicPool();
    }
}
