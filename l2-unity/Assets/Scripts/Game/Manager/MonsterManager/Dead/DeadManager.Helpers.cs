using System;

using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class DeadManager : MonoBehaviour, IDead
{
    private void Finish(DeadData data)
    {
        OnCorpseFadeFinished?.Invoke(data);
    }

    void CompleteFadeVisualImmediately(DeadData data)
    {
        Finish(data);
    }

    private void Remove(List<int> remove)
    {
        for (int i = 0; i < remove.Count; i++)
        {
            _dict.Remove(remove[i]);
        }

        remove.Clear();
    }

    public void ClearAllFadingCorpsesImmediately()
    {
        if (_dict == null || _dict.Count == 0)
        {
            return;
        }

        var snapshot = new List<DeadData>(_dict.Values);
        _dict.Clear();
        _remove.Clear();

        for (int i = 0; i < snapshot.Count; i++)
        {
            Finish(snapshot[i]);
        }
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