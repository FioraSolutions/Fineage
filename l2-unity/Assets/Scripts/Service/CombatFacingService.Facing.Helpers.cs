using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public sealed partial class CombatFacingService : MonoBehaviour
{
    public void EndFollow(int objectId, string reason)
    {
        if (objectId == 0)
        {
            return;
        }

        Tracker.End(objectId);
    }

    public void EndFollowLocal(string reason = "local")
    {
        int id = ResolveLocalObjectId();
        if (id != 0)
        {
            EndFollow(id, reason);
        }
    }

    public void EndFollowAll()
    {
        Tracker.Clear();
    }
}
