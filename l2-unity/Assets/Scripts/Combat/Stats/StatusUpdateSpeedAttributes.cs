using System;

/// <summary>
/// Applies Interlude StatusUpdate ATK_SPD (0x12) and CAST_SPD (0x18) to entity stats and animation (#2260).
/// </summary>
public static class StatusUpdateSpeedAttributes
{
    public static bool TryApply(Entity entity, int attributeId, int value)
    {
        if (entity == null)
            return false;

        switch ((StatusUpdate.AttributeType)attributeId)
        {
            case StatusUpdate.AttributeType.ATK_SPD:
                ApplyAttackSpeed(entity, value);
                return true;
            case StatusUpdate.AttributeType.CAST_SPD:
                ApplyCastSpeed(entity, value);
                return true;
            default:
                return false;
        }
    }

    static void ApplyAttackSpeed(Entity entity, int value)
    {
        if (value <= 0)
        {
            FineageLog.Error(
                FineageLogCategory.Net,
                "StatusUpdate ATK_SPD: non-positive value=" + value +
                " for objectId=" + (entity.Identity != null ? entity.Identity.Id : 0));
            return;
        }

        Stats stats = entity.Stats;
        stats.PAtkSpd = value;
        stats.PAtkRealSpeed = value;

        if (entity is MonsterEntity || entity is NpcEntity)
            entity.UpdateNpcPAtkSpd(value);
        else
            entity.UpdatePAtkSpeed(value);
    }

    static void ApplyCastSpeed(Entity entity, int value)
    {
        if (value <= 0)
        {
            FineageLog.Error(
                FineageLogCategory.Net,
                "StatusUpdate CAST_SPD: non-positive value=" + value +
                " for objectId=" + (entity.Identity != null ? entity.Identity.Id : 0));
            return;
        }

        entity.UpdateMAtkSpeed(value);
    }
}