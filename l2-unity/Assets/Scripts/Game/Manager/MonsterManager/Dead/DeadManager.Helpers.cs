using System;

using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class DeadManager : MonoBehaviour, IDead
{
    private void Finish(DeadData data)
    {
        int id = data.GetIdEntity();
        if (id != 0)
        {
            OnReadyToRemove?.Invoke(id);
        }
    }

    private void Remove(List<int> remove)
    {
        for (int i = 0; i < remove.Count; i++)
        {
            _dict.Remove(remove[i]);
        }

        remove.Clear();
    }

    /// <summary>Stops corpse fade timers without invoking <see cref="OnReadyToRemove"/> (world session is ending).</summary>
    public void HaltCorpseTimersForWorldTeardown()
    {
        if (_dict == null || _dict.Count == 0)
            return;

        _dict.Clear();
        _remove.Clear();
    }

    private void WireManagerInteractionPacketServices()
    {
        ManagerInteractionPacketServices.Bind(actorFade: _actorFade);
    }

    void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
            _instance = null;
    }
}
