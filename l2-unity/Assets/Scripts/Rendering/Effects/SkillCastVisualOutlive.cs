using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lets a skill cast visual finish after its session ended (supersede / run complete) without blocking the next cast (#3052).
/// Detached outlives are torn down when the caster dies or the pawn returns to pool.
/// </summary>
public sealed class SkillCastVisualOutlive : MonoBehaviour
{
    static readonly Dictionary<int, List<SkillCastVisualOutlive>> LiveByCasterObjectId =
        new Dictionary<int, List<SkillCastVisualOutlive>>();

    float _stopAfterRealtime = -1f;
    int _casterObjectId;

    public static void AttachIfNeeded(GameObject visualRoot, float remainingPresentationSeconds, int casterObjectId)
    {
        if (visualRoot == null || remainingPresentationSeconds <= 0f)
        {
            return;
        }

        if (casterObjectId <= 0 &&
            SkillCastVisualTag.TryGetCast(visualRoot, out int tagCaster, out _))
        {
            casterObjectId = tagCaster;
        }

        SkillCastVisualOutlive tracker = visualRoot.GetComponent<SkillCastVisualOutlive>();
        if (tracker == null)
        {
            tracker = visualRoot.AddComponent<SkillCastVisualOutlive>();
        }

        tracker._casterObjectId = casterObjectId;
        tracker._stopAfterRealtime = Time.realtimeSinceStartup + remainingPresentationSeconds;
        Register(tracker);
    }

    /// <summary>Stops every outliving cast visual for <paramref name="casterObjectId"/> (death / pool reuse).</summary>
    public static void EndForCaster(int casterObjectId)
    {
        if (casterObjectId <= 0 || !LiveByCasterObjectId.TryGetValue(casterObjectId, out List<SkillCastVisualOutlive> live))
        {
            return;
        }

        SkillCastVisualOutlive[] snapshot = live.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            SkillCastVisualOutlive tracker = snapshot[i];
            if (tracker == null)
                continue;
            tracker.StopAndDestroy();
        }

        live.Clear();
        LiveByCasterObjectId.Remove(casterObjectId);
    }

    static void Register(SkillCastVisualOutlive tracker)
    {
        if (tracker == null || tracker._casterObjectId <= 0)
        {
            return;
        }

        if (!LiveByCasterObjectId.TryGetValue(tracker._casterObjectId, out List<SkillCastVisualOutlive> list))
        {
            list = new List<SkillCastVisualOutlive>();
            LiveByCasterObjectId[tracker._casterObjectId] = list;
        }

        if (!list.Contains(tracker))
        {
            list.Add(tracker);
        }
    }

    static void Unregister(SkillCastVisualOutlive tracker)
    {
        if (tracker == null || tracker._casterObjectId <= 0)
        {
            return;
        }

        if (!LiveByCasterObjectId.TryGetValue(tracker._casterObjectId, out List<SkillCastVisualOutlive> list))
        {
            return;
        }

        list.Remove(tracker);
        if (list.Count == 0)
        {
            LiveByCasterObjectId.Remove(tracker._casterObjectId);
        }
    }

    void OnDestroy() => Unregister(this);

    void Update()
    {
        if (_stopAfterRealtime > 0f && Time.realtimeSinceStartup >= _stopAfterRealtime)
        {
            DestroyOutliveRoot();
            return;
        }

        if (ParticleEmitterV2.TryAllComplete(transform, out bool anyEnabled) && anyEnabled)
        {
            DestroyOutliveRoot();
        }
    }

    void StopAndDestroy()
    {
        if (this == null)
            return;

        Unregister(this);
        ParticleEmitterV2.StopAll(transform);
        DestroyOutliveRoot();
    }

    void DestroyOutliveRoot()
    {
        if (this == null)
            return;

        GameObject root = gameObject;
        if (root == null)
            return;

        if (Application.isPlaying)
            Destroy(root);
        else
            DestroyImmediate(root);
    }
}