using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public abstract partial class AbstractGetCache
{
    /// <summary>
    /// Legacy per-race hair index patch. It only existed to paper over the stale
    /// style-major stride in CacheHair (FFighter style 1 aliased onto style 0). With the
    /// stride corrected, every race resolves its own asset at the plain index, so the
    /// remap would now redirect a correct slot onto the wrong style.
    /// </summary>
    private byte GetRemappedIndex(CharacterRaceAnimation raceId, byte index) {
        return index;
    }

    public GameObject GetNpc(string meshname)
    {
        L2Npc npc = null;
        _npcs.TryGetValue(meshname, out npc);
        
        if (npc == null)
        {
            // Debug.LogWarning($"Can't find npc {meshname} model in ModelTable.");
            return null;
        }

        return npc.baseModel;
    }
}
