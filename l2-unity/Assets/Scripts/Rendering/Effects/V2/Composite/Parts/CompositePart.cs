using UnityEngine;

[System.Serializable]
public abstract partial class CompositePart : ISerializationCallbackReceiver
{
    public string name;
    public BaseEffect prefab;
    public float scale = 1f;
    public CompositePartSpawnTiming spawnTiming = CompositePartSpawnTiming.Immediate;
    public float spawnDelaySeconds;
    [Tooltip("Where this part appears. Spawn Timing is when.")]
    public EffectAttachmentPoint spawnAttachmentPoint;
    public string boneName;
    public Vector3 spawnOffset;
    public bool spawnOffsetLocal = true;
    /// <summary>Resolver-owned parts: a named bone that is missing is an error, not a root substitute.</summary>
    public bool requireNamedBone;
    /// <summary>Skill <c>attach_on=8</c>: UKX mesh alias tag via <see cref="EffectBoneAliasTable"/> (with head/root fallback).</summary>
    public bool requireEffectBoneAlias;
    /// <summary>Alias-table offset in follow-bone local space (applied once with <see cref="spawnOffset"/>).</summary>
    public Vector3 boneAliasLocalOffset;
    public bool boneOnTarget;
    /// <summary>H5 attach_on 2/3 with bSpawnOnTarget: weapon socket on the target pawn.</summary>
    public bool weaponSocketOnTarget;
    public bool follow = true;
    public bool inheritRotation;
    /// <summary>Authored Unreal rotator converted to Unity euler degrees.</summary>
    public Vector3 spawnEuler;
    /// <summary>Official RotPerSecond converted to Unity euler degrees per second.</summary>
    public Vector3 rotPerSecondEuler;
    public bool rotEmitter;
    public bool selfRotation;
    public bool directional;
    /// <summary>Skill _ta only: anchor WorldHitPoint on the retail cylinder center instead of the combat hit point.</summary>
    public bool skillWorldHitAtRetailCylinderCenter;
    // Nested SerializeReference inside a SerializeReference part orphans RefIds
    // (missing 1008/1009) on prefab save. Runtime uses spawnAttachmentPoint.
    // Kept only to migrate old prefabs in OnAfterDeserialize.
    [HideInInspector]
    [SerializeReference] public EffectPlacement placement;

    public bool IsSpawnable => prefab != null;

    public virtual bool WantsAnimationShoot =>
        spawnTiming == CompositePartSpawnTiming.OnAnimationShoot;

    public virtual bool WantsHitCollider =>
        spawnTiming == CompositePartSpawnTiming.OnHitCollider;

    public virtual bool IsLaunchedProjectile => false;

    /// <summary>
    /// Independent burst (skill _ta): plays out after the composite GO is gone.
    /// Generic weapon/bow hit FX are separate; this is the skill overlay.
    /// </summary>
    public virtual bool OutlivesComposite => false;

    /// <summary>
    /// Stationary cast FX stretch GO life to server HitTime. Shot / impact do not.
    /// </summary>
    public virtual bool UsesCastHitLifetime =>
        spawnTiming != CompositePartSpawnTiming.OnHitCollider;

    /// <summary>
    /// AttachToBone: keep the weapon socket rotation so Relative CS +X is the blade.
    /// </summary>
    public virtual bool UsesWeaponBoneRotation => false;

    /// <summary>
    /// Part-owned playback policy. ParticleGroupV2 only receives a window + stop mode.
    /// </summary>






}
