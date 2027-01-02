using Fineage.Net.Contract;

public sealed partial class NetSession
{
    static AttackHitNet[] FilterAttackSplashHits(int primaryTargetId, AttackHitNet[] extra)
    {
        if (extra == null || extra.Length == 0)
            return extra;

        int kept = 0;
        for (int i = 0; i < extra.Length; i++)
        {
            AttackHitNet row = extra[i];
            int targetId = row != null && row.TargetObjectId > 0 ? row.TargetObjectId : primaryTargetId;
            if (targetId != primaryTargetId && !ZoneWireGenerationGate.AllowsAttackSplashTarget(targetId))
            {
                ZoneWireGenerationDropLog.MaybeLog(
                    "AttackState:splash",
                    targetId,
                    0,
                    RelationForSplashDrop(targetId));
                continue;
            }

            kept++;
        }

        if (kept == extra.Length)
            return extra;

        if (kept == 0)
            return System.Array.Empty<AttackHitNet>();

        var filtered = new AttackHitNet[kept];
        int write = 0;
        for (int i = 0; i < extra.Length; i++)
        {
            AttackHitNet row = extra[i];
            int targetId = row != null && row.TargetObjectId > 0 ? row.TargetObjectId : primaryTargetId;
            if (targetId != primaryTargetId && !ZoneWireGenerationGate.AllowsAttackSplashTarget(targetId))
                continue;
            filtered[write++] = row;
        }

        return filtered;
    }

    static ZoneWireGenerationGate.Relation RelationForSplashDrop(int targetObjectId)
    {
        if (targetObjectId <= 0)
            return ZoneWireGenerationGate.Relation.InvalidObjectId;
        if (!ZoneWireEntityRegistry.HasSlot(targetObjectId))
            return ZoneWireGenerationGate.Relation.NoSlot;
        if (ZoneWireEntityRegistry.TryGetSlotOccupied(targetObjectId, out bool occupied) && !occupied)
            return ZoneWireGenerationGate.Relation.Despawned;
        return ZoneWireGenerationGate.Relation.Stale;
    }

    bool TryGateEntityDelta(string packetName, int objectId, uint wireGeneration)
    {
        if (ZoneWireGenerationGate.AllowsEntityDelta(objectId, wireGeneration))
        {
            ZoneWireGenerationGateApplyProbe.NoteEntityDeltaApplied();
            return true;
        }

        ZoneWireGenerationDropLog.MaybeLog(
            packetName,
            objectId,
            wireGeneration,
            ZoneWireGenerationGate.Classify(objectId, wireGeneration));
        return false;
    }

    bool TryGatePresenceRefresh(string packetName, ulong entityValue, uint wireGeneration, bool allowSelfWithoutGen)
    {
        int objectId = (int)entityValue;
        ZoneWireGenerationGate.Relation rel = ZoneWireGenerationGate.Classify(objectId, wireGeneration);
        if (rel == ZoneWireGenerationGate.Relation.ZeroGeneration
            && allowSelfWithoutGen
            && ZoneWireGenerationGate.AllowsSelfSheetWithoutGeneration(objectId, SessionObjectId))
            return true;

        if (!ZoneWireGenerationGate.AllowsPresenceRefresh(objectId, wireGeneration))
        {
            ZoneWireGenerationDropLog.MaybeLog(packetName, objectId, wireGeneration, rel);
            return false;
        }

        ZoneWireEntityRegistry.NoteWirePresence(objectId, wireGeneration);
        ZoneWireGenerationGateApplyProbe.NotePresenceRefreshApplied();
        return true;
    }
}