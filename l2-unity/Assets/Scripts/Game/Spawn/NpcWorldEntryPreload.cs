using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Preload npcgrp meshes for knownlist NPCs while the world loading screen is still up.</summary>
public static class NpcWorldEntryPreload
{
    public static IEnumerator PreloadKnownlistMeshes(NpcModelStore modelStore, NpcgrpTable npcGrps)
    {
        if (modelStore == null || npcGrps == null)
            yield break;

        NpcInfoDto[] npcs = StorageNpc.getInstance().CopyNpcs();
        if (npcs == null || npcs.Length == 0)
            yield break;

        var meshes = new List<string>();
        var seen = new HashSet<string>();
        for (int i = 0; i < npcs.Length; i++)
        {
            NpcInfoDto npc = npcs[i];
            if (npc?.Identity == null)
                continue;
            int visualId = npc.Identity.NpcId;
            Npcgrp grp = npcGrps.GetNpcgrp(visualId);
            if (grp == null)
                grp = npcGrps.GetNpcgrp(PetVisuals.VisualNpcId(npc.Identity.NpcId));
            if (grp == null || NpcMeshless.IsMeshless(grp.Mesh))
                continue;
            if (seen.Add(grp.Mesh))
                meshes.Add(grp.Mesh);
        }

        yield return modelStore.PreloadMeshes(meshes);
    }
}