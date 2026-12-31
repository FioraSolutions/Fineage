using System;

using System.Collections.Generic;
using UnityEngine;
using VContainer;

public partial class DeadManager : MonoBehaviour, IDead
{
    private void Awake()
    {
        if ((_instance as UnityEngine.Object) == null)
        {
            _instance = this;
            _dict = new Dictionary<int, DeadData>();
            _remove = new List<int>();
            App.InjectGameObject(gameObject);
            WireManagerInteractionPacketServices();
        }
        else
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        WireManagerInteractionPacketServices();
    }

    void Update()
    {
        if (_dict == null || _dict.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<int, DeadData> kvp in _dict)
        {
            DeadData data = kvp.Value;
            if (data == null || !data.IsValid())
            {
                if (data != null)
                {
                    Finish(data);
                }

                _remove.Add(kvp.Key);
                continue;
            }

            L2ActorFade fade = ActorFade;
            if (fade == null)
            {
                Finish(data);
                _remove.Add(kvp.Key);
                continue;
            }

            data.AddElapsed(Time.deltaTime);
            if (data.Elapsed > L2ActorFade.DurationSeconds)
            {
                Finish(data);
                _remove.Add(kvp.Key);
                continue;
            }

            data.SetAlphaByte(fade, fade.AlphaByte(data.Elapsed));
        }

        Remove(_remove);
    }

    public void BeginDetachedCorpseFade(CorpseFadeSession session)
    {
        if (session == null || session.Entity == null)
        {
            return;
        }

        DeadData data = new DeadData(session.Entity, session.PoolType);
        int fadeKey = data.FadeKey;
        if (fadeKey == 0 || _dict.ContainsKey(fadeKey))
        {
            return;
        }

        L2ActorFade fade = ActorFade;
        if (fade == null)
        {
            CompleteFadeVisualImmediately(data);
            return;
        }

        if (!data.TryBeginFade(fade, _effectRecoveredScratch))
        {
            if (session.WasVisibilityCulled)
            {
                CompleteFadeVisualImmediately(data);
                return;
            }

            int objectId = session.FormerObjectId;
            string label = session.Entity.name;
            Debug.LogError(
                "[DeadManager] Corpse fade could not start for objectId="
                + objectId
                + " name="
                + label
                + " after VFX teardown; corpse will despawn without fade.");
            CompleteFadeVisualImmediately(data);
            return;
        }

        data.SetAlphaByte(fade, 255);
        _dict.Add(fadeKey, data);
    }
}