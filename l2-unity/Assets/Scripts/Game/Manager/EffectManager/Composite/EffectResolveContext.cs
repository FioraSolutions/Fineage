using UnityEngine;

public class EffectResolveContext
{
    public int CasterUserId;
    public int TargetUserId;

    public Entity CasterEntity;
    public Entity TargetEntity;

    public Transform CasterTransform;
    public Transform TargetTransform;

    public MagicCastData CastData;

    /// <summary>Pipeline cast generation for skill visuals started through <see cref="SkillCastVisualTag"/> (#2870 / #2758).</summary>
    public ulong CastGeneration;

    public bool HasHitPoint;
    public Vector3 HitPoint;
    public bool HasHitDirection;
    public Vector3 HitDirection;

    /// <summary>
    /// When true, <see cref="EffectAttachmentPoint.WorldHitPoint"/> uses the target retail cylinder center
    /// (skill impact / _ta placement). Non-skill effects leave this false and honor <see cref="HasHitPoint"/>.
    /// </summary>
    public bool SkillWorldHitAtRetailCylinderCenter;

    /// <summary>
    /// When true, <see cref="EffectAttachmentPoint.WeaponSocket"/> and
    /// <see cref="EffectAttachmentPoint.LeftWeaponSocket"/> resolve on <see cref="TargetEntity"/>.
    /// </summary>
    public bool WeaponSocketOnTarget;
}
