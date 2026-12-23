using UnityEngine;

public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    void Awake()
    {
        _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();
    }

    void LateUpdate()
    {
        if (!Application.isPlaying)
            return;
        SyncNow();
    }

    /// <summary>
    /// Synchronizes all active Interlude abnormal visual effects (prefabs, stun stars,
    /// material tints, animation freeze/pose, stealth fade, BigHead/BigBody scale)
    /// against the entity's current abnormal bitmask and effect list.
    /// </summary>
    public void SyncNow()
    {
        if (_entity == null)
            _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();

        if (_entity == null || _entity.IsDead())
        {
            ClearAllVisuals();
            return;
        }

        AbnormalAveFlags flags = AbnormalVisualCatalog.ResolveFlags(
            _entity.AbnormalEffectMask,
            _entity.SpecialAbnormalEffectMask,
            _entity.TargetEffects,
            out uint unknownNormal,
            out uint unknownSpecial);

        if ((unknownNormal & ~_loggedUnknownNormalBits) != 0u
            || (unknownSpecial & ~_loggedUnknownSpecialBits) != 0u)
        {
            _loggedUnknownNormalBits |= unknownNormal;
            _loggedUnknownSpecialBits |= unknownSpecial;
            Debug.LogError(
                "[AVE] Unmapped Interlude abnormal visual effect bit(s) on '" + gameObject.name
                + "': normal=0x" + unknownNormal.ToString("X8")
                + ", special=0x" + unknownSpecial.ToString("X8") + ".");
        }

        AbnormalPoseKind pose = AbnormalVisualCatalog.ResolvePose(flags);

        if (pose != _pose)
            ApplyPose(pose);
        if (flags != _flags)
        {
            SyncFx(flags);
            SyncTint(flags);
            SyncBigHead(flags);
            SyncBigBody(flags);
        }
        SyncStealth(flags);

        _pose = pose;
        _flags = flags;
        EnforceAnimFreeze();
    }

    /// <summary>Detaches every active abnormal visual and restores animator, materials, and scales.</summary>
    public void ClearAllVisuals()
    {
        ClearAnimFreeze();
        ClearTint();
        ClearAllFx();
        ClearStunStars();
        ClearStealth();
        ClearBigHead();
        ClearBigBody();
        _pose = AbnormalPoseKind.None;
        _flags = AbnormalAveFlags.None;
        _loggedUnknownNormalBits = 0u;
        _loggedUnknownSpecialBits = 0u;
    }
}
