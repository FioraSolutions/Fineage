using UnityEngine;

/// <summary>Captures <see cref="SkillTargetSnapshot"/> from the packet fields present at <c>MagicSkillUse</c> arrival.</summary>
public static class SkillCastTargetCapture
{
    public static SkillTargetSnapshot FromMagic(MagicSkillUseDto magic, int casterObjectId)
    {
        if (magic == null)
            return SkillTargetSnapshot.None;

        int targetId = magic.TargetId;
        if (casterObjectId > 0 && targetId == casterObjectId)
            return new SkillTargetSnapshot(SkillTargetKind.Self, targetId, magic.TargetPos);

        if (targetId > 0)
            return new SkillTargetSnapshot(SkillTargetKind.Entity, targetId, magic.TargetPos);

        if (magic.TargetPos != Vector3.zero)
            return new SkillTargetSnapshot(SkillTargetKind.Ground, 0, magic.TargetPos);

        return SkillTargetSnapshot.None;
    }
}