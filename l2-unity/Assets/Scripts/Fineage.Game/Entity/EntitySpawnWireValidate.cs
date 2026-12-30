using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>#1824: reject invalid EntitySpawn fields before any world/UI state mutates.</summary>
public static class EntitySpawnWireValidate
{
    const string LogPrefix = "EntitySpawn:";

    static readonly Dictionary<long, int> RejectLogCounts = new Dictionary<long, int>();

    public static bool TryAccept(EntitySpawnMsg spawn, out string rejectReason)
    {
        rejectReason = null;
        if (spawn == null)
        {
            rejectReason = "null spawn message";
            return false;
        }

        int objectId = (int)spawn.EntityValue;
        if (spawn.MaxHp <= 0)
        {
            rejectReason = FormatReject(objectId, "MaxHp", spawn.MaxHp.ToString());
            LogReject(objectId, "MaxHp", rejectReason);
            return false;
        }

        if (spawn.PAtkSpd <= 0)
        {
            rejectReason = FormatReject(objectId, "PAtkSpd", spawn.PAtkSpd.ToString());
            LogReject(objectId, "PAtkSpd", rejectReason);
            return false;
        }

        if (spawn.MAtkSpd <= 0)
        {
            rejectReason = FormatReject(objectId, "MAtkSpd", spawn.MAtkSpd.ToString());
            LogReject(objectId, "MAtkSpd", rejectReason);
            return false;
        }

        if (!IsValidSpeed(spawn.RunSpeed))
        {
            rejectReason = FormatReject(objectId, "RunSpeed", spawn.RunSpeed.ToString("R"));
            LogReject(objectId, "RunSpeed", rejectReason);
            return false;
        }

        if (!IsValidSpeed(spawn.WalkSpeed))
        {
            rejectReason = FormatReject(objectId, "WalkSpeed", spawn.WalkSpeed.ToString("R"));
            LogReject(objectId, "WalkSpeed", rejectReason);
            return false;
        }

        if (spawn.Kind == EntityKindNet.Player)
        {
            if (spawn.Race < 0 || spawn.Race > (int)CharacterRace.Dwarf)
            {
                rejectReason = FormatReject(objectId, "Race", spawn.Race.ToString());
                LogReject(objectId, "Race", rejectReason);
                return false;
            }
        }

        return true;
    }

    /// <summary>Accepted spawns: race/class mismatch and stationary NPC notices (no stat substitution).</summary>
    public static void LogNonBlockingIssues(EntitySpawnMsg spawn)
    {
        if (spawn == null)
            return;

        if (spawn.Kind == EntityKindNet.Player)
            LogRaceClassMismatch(spawn);

        if (spawn.Kind == EntityKindNet.Npc)
            LogStationaryNpcIfNeeded(spawn);
    }

    public static int PlayerRaceOrDie(EntitySpawnMsg spawn)
    {
        if (spawn == null)
            throw new ArgumentNullException(nameof(spawn));
        return spawn.Race;
    }

    static bool IsValidSpeed(float speed) =>
        !float.IsNaN(speed) && !float.IsInfinity(speed) && speed >= 0f;

    static string FormatReject(int objectId, string field, string packetValue) =>
        LogPrefix + " rejecting objectId=" + objectId + " invalid " + field + " (packet=" + packetValue + ")";

    static void LogReject(int objectId, string field, string message)
    {
        long key = LogKey(objectId, field);
        RejectLogCounts.TryGetValue(key, out int count);
        RejectLogCounts[key] = count + 1;
        if (count == 0)
            FineageLog.Error(FineageLogCategory.Net, message);
        else if (count == 1)
            FineageLog.Error(FineageLogCategory.Net, message + " (repeated; further rejects for this objectId+" + field + " counted only)");
    }

    static void LogRaceClassMismatch(EntitySpawnMsg spawn)
    {
        MapClassId.Init();
        CharacterRace fromClass = MapClassId.GetCharacterRace(spawn.ClassId);
        if ((int)fromClass == spawn.Race)
            return;

        int objectId = (int)spawn.EntityValue;
        string message = LogPrefix + " Race byte=" + spawn.Race + " does not match classId=" + spawn.ClassId
            + " (expected race " + (int)fromClass + ") for objectId=" + objectId + "; applying wire Race without correction";
        LogOncePerNpcField(objectId, "RaceClassMismatch", message);
    }

    static void LogStationaryNpcIfNeeded(EntitySpawnMsg spawn)
    {
        if (EntitySpawnApply.IsLiveDoorSpawn(spawn.TemplateId, spawn.Name))
            return;
        if (spawn.RunSpeed > 0.001f || spawn.WalkSpeed > 0.001f)
            return;

        int npcId = spawn.TemplateId;
        string message = LogPrefix + " stationary npcId=" + npcId + " objectId=" + (int)spawn.EntityValue
            + " (run=0 walk=0)";
        LogOncePerNpcField(npcId, "StationarySpeed", message);
    }

    static long LogKey(int id, string field)
    {
        unchecked
        {
            uint tail = 0;
            for (int i = 0; i < field.Length; i++)
                tail = tail * 31 + field[i];
            return ((long)id << 32) | tail;
        }
    }

    static void LogOncePerNpcField(int npcId, string field, string message)
    {
        long key = LogKey(npcId, field);
        if (RejectLogCounts.TryGetValue(key, out int count) && count > 0)
        {
            RejectLogCounts[key] = count + 1;
            return;
        }

        RejectLogCounts[key] = 1;
        FineageLog.Error(FineageLogCategory.Net, message);
    }

}