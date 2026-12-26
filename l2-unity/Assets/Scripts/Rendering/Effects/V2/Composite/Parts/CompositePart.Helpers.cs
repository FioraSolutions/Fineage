using UnityEngine;

public abstract partial class CompositePart : ISerializationCallbackReceiver
{
    public virtual void OnAnimationShoot(BaseEffect instance, EffectResolveContext context)
    {
    }

    public virtual bool TryResolveSpawn(
        IEffectAttachmentResolver resolver,
        EffectResolveContext context,
        out Transform followTransform,
        out Vector3 worldPosition)
    {
        boneAliasLocalOffset = Vector3.zero;
        if (requireEffectBoneAlias && !string.IsNullOrEmpty(boneName))
        {
            if (TryResolveEffectBoneAlias(this, context, boneOnTarget, boneName, out followTransform, out worldPosition))
                return true;
            followTransform = null;
            worldPosition = Vector3.zero;
            return false;
        }

        if (requireNamedBone && !string.IsNullOrEmpty(boneName))
        {
            if (TryFindNamedBone(context, boneOnTarget, boneName, out followTransform, out worldPosition))
                return true;

            Debug.LogError(
                "[SkillVisual] missing bone=" + boneName +
                " effect=" + name +
                " onTarget=" + boneOnTarget);
            followTransform = null;
            worldPosition = Vector3.zero;
            return false;
        }

        if (!string.IsNullOrEmpty(boneName))
        {
            var bonePlacement = new BonePlacement { boneName = boneName };
            if (bonePlacement.TryResolve(resolver, context, out followTransform, out worldPosition))
            {
                return true;
            }
        }

        followTransform = null;
        worldPosition = Vector3.zero;
        if (resolver != null)
        {
            bool previousSkillHit = false;
            if (context != null)
            {
                previousSkillHit = context.SkillWorldHitAtRetailCylinderCenter;
                context.SkillWorldHitAtRetailCylinderCenter = skillWorldHitAtRetailCylinderCenter;
            }

            try
            {
                if (resolver.Resolve(spawnAttachmentPoint, context, out followTransform, out worldPosition))
                    return true;
            }
            finally
            {
                if (context != null)
                    context.SkillWorldHitAtRetailCylinderCenter = previousSkillHit;
            }
        }

        return placement != null &&
               placement.TryResolve(resolver, context, out followTransform, out worldPosition);
    }

    static bool TryResolveEffectBoneAlias(
        CompositePart part,
        EffectResolveContext context,
        bool onTarget,
        string aliasTag,
        out Transform followTransform,
        out Vector3 worldPosition)
    {
        followTransform = null;
        worldPosition = Vector3.zero;
        if (part == null || context == null || string.IsNullOrEmpty(aliasTag))
            return false;

        Entity who = onTarget ? context.TargetEntity : context.CasterEntity;
        if (who == null)
            return false;

        int skillId = context.CastData != null ? context.CastData.SkillId : 0;
        string meshName = EffectBoneAliasResolver.PrimaryMeshNameForEntity(who.gameObject);
        var warn = new EffectBoneAliasResolver.SkillVisualWarnSink(skillId, meshName, aliasTag);
        EffectBoneAliasResolver.Result result = EffectBoneAliasResolver.Resolve(
            who.gameObject,
            who,
            aliasTag,
            EffectBoneAliasResolver.ResolveMode.SkillAttachAlias,
            warn);
        if (result.Bone == null)
        {
            if (!EffectBoneAliasTable.IsKnownAlias(aliasTag))
            {
                var err = new EffectBoneAliasResolver.SkillVisualErrorSink(skillId, meshName, aliasTag);
                err.Error(
                    "[SkillVisual] unknown alias tag=" + aliasTag +
                    " effect=" + part.name +
                    " skillId=" + skillId.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    " mesh=" + meshName +
                    " (no literal bone; table does not define this tag); not spawning.");
            }

            return false;
        }

        followTransform = result.Bone;
        worldPosition = result.Bone.position;
        part.boneAliasLocalOffset = result.LocalOffsetUnityMeters;
        return true;
    }

    static bool TryFindNamedBone(
        EffectResolveContext context,
        bool onTarget,
        string bone,
        out Transform followTransform,
        out Vector3 worldPosition)
    {
        followTransform = null;
        worldPosition = Vector3.zero;
        if (context == null || string.IsNullOrEmpty(bone))
            return false;

        Entity who = onTarget ? context.TargetEntity : context.CasterEntity;
        if (who == null || who.Gear == null)
            return false;

        Transform found = who.Gear.FindRecursiveBone(bone);
        if (found == null)
            return false;

        followTransform = found;
        worldPosition = found.position;
        return true;
    }

    public void OnBeforeSerialize()
    {
    }

    public void OnAfterDeserialize()
    {
        if (placement is BonePlacement bone && !string.IsNullOrEmpty(bone.boneName))
        {
            boneName = bone.boneName;
        }

        if (spawnAttachmentPoint == EffectAttachmentPoint.CasterRoot && placement != null)
        {
            spawnAttachmentPoint = EffectPlacement.ToAttachment(placement);
        }
    }
}
