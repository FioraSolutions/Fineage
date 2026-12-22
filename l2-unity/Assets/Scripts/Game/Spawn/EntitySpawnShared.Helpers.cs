using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public static partial class EntitySpawnShared
{
    /// <summary>
    /// One NPC whose Interlude data or prefab is missing cannot be built. Fail loud (once per npcId) and let the caller
    /// drop just that entity: throwing here aborted <c>FlushKnownlist</c> mid-loop on enter-world, so every NPC and
    /// monster queued after the broken one (e.g. npcId 31087 priest_of_dusk, no prefab) was never spawned.
    /// </summary>
    static void ReportUnresolved(EntityIdentity identity, string reason)
    {
        int npcId = identity != null ? identity.NpcId : 0;
        if (!ReportedUnresolvedNpcIds.Add(npcId))
            return;

        Debug.LogError("[NpcSpawn] Interlude data missing: cannot spawn npcId=" + npcId
            + " objectId=" + (identity != null ? identity.Id : 0)
            + " name='" + (identity != null ? identity.Name : "") + "'"
            + " (Npcgrp_Classic.txt / NpcName_Classic-eu.txt / imported mesh folders): " + reason
            + ". This NPC is skipped; the rest of the knownlist keeps spawning.");
    }

    static void ReportSubstituted(int npcId, string wanted, string used)
    {
        string key = wanted + " -> " + used;
        if (!ReportedSubstitutedMeshes.Add(key))
            return;
        // Art-pack gap (prefab absent under Resources/Data/Animations/...), not a broken texture.
        // Once per wanted→used pair per play session so enter-world knownlist does not flood the console.
        FineageLog.Info(
            FineageLogCategory.World,
            "NpcInfo npcId=" + npcId + " art pack missing mesh '" + wanted
            + "'; stand-in '" + used + "'");
    }
}
