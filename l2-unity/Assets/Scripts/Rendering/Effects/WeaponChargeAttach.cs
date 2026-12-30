using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Resolves where a weapon-charge VFX parents on a pawn (player weapon bone, pet alias bone, or creature head).
/// Never returns world origin or an unattached point.
/// </summary>
public static class WeaponChargeAttach
{
    static readonly HashSet<string> LoggedAttachFailures = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Retail beast shots use <c>soulshot1</c> / <c>soulshot2</c> mesh aliases (skill-effect-placement.tsv).</summary>
    public const string BeastSoulAliasPrimary = "soulshot1";
    public const string BeastSoulAliasSecondary = "soulshot2";

    public static bool TryResolve(Entity entity, int chargeSkillId, out Transform attach)
    {
        attach = null;
        if (entity == null)
            return false;

        Transform weapon = entity.GetWeaponTransform();
        if (weapon != null && weapon != entity.transform && IsSaneWorldPoint(weapon.position))
        {
            attach = weapon;
            return true;
        }

        if (TryAliasBone(entity, BeastSoulAliasPrimary, chargeSkillId, out attach) ||
            TryAliasBone(entity, BeastSoulAliasSecondary, chargeSkillId, out attach))
            return true;

        Transform head = EffectBoneAliasResolver.ResolveHeadBone(entity.transform);
        if (head != null && head != entity.transform && IsSaneWorldPoint(head.position))
        {
            attach = head;
            return true;
        }

        if (entity.transform != null && IsSaneWorldPoint(entity.transform.position))
        {
            attach = entity.transform;
            return true;
        }

        return false;
    }

    static bool TryAliasBone(Entity entity, string aliasTag, int chargeSkillId, out Transform attach)
    {
        attach = null;
        EffectBoneAliasResolver.Result result = EffectBoneAliasResolver.Resolve(
            entity.gameObject,
            entity,
            aliasTag,
            EffectBoneAliasResolver.ResolveMode.SkillAttachAlias,
            null);
        if (result.Bone == null || !IsSaneWorldPoint(result.Bone.position))
            return false;
        attach = result.Bone;
        return true;
    }

    static bool IsSaneWorldPoint(Vector3 p) =>
        !(Mathf.Approximately(p.x, 0f) && Mathf.Approximately(p.y, 0f) && Mathf.Approximately(p.z, 0f));

    public static void LogAttachFailureOnce(int effectId, Entity entity, int chargeSkillId)
    {
        string model = entity != null ? entity.name : "null-entity";
        string mesh = entity != null ? EffectBoneAliasResolver.PrimaryMeshNameForEntity(entity.gameObject) : "-";
        string key = effectId + "|" + model + "|" + mesh;
        if (!LoggedAttachFailures.Add(key))
            return;
        Debug.LogError(
            "[WeaponCharge] cannot attach charge effectId=" + effectId +
            " chargeSkillId=" + chargeSkillId +
            " entity=" + model +
            " mesh=" + mesh +
            " (no weapon transform, soulshot alias, head bone, or sane entity position)");
    }
}