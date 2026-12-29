using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    void RegisterSynthesizedPartBone(Transform bone)
    {
        if (bone == null)
            return;
        if (!_synthesizedPartBones.Contains(bone))
            _synthesizedPartBones.Add(bone);
    }

    void PurgeUnreferencedSynthesizedPartBones(IReadOnlyList<SkinnedMeshRenderer> destinations)
    {
        if (_synthesizedPartBones.Count == 0)
            return;

        var live = new HashSet<Transform>();
        if (destinations != null)
        {
            for (int i = 0; i < destinations.Count; i++)
            {
                SkinnedMeshRenderer smr = destinations[i];
                if (smr == null)
                    continue;
                Transform[] bones = smr.bones;
                if (bones == null)
                    continue;
                for (int b = 0; b < bones.Length; b++)
                {
                    if (bones[b] != null)
                        live.Add(bones[b]);
                }
            }
        }

        foreach (KeyValuePair<int, List<Transform>> kv in _ownedProxies)
        {
            List<Transform> proxies = kv.Value;
            if (proxies == null)
                continue;
            for (int p = 0; p < proxies.Count; p++)
            {
                if (proxies[p] != null)
                    live.Add(proxies[p]);
            }
        }

        for (int i = _synthesizedPartBones.Count - 1; i >= 0; i--)
        {
            Transform bone = _synthesizedPartBones[i];
            if (bone == null || !live.Contains(bone))
            {
                if (bone != null)
                    DestroyImmediate(bone.gameObject);
                _synthesizedPartBones.RemoveAt(i);
            }
        }
    }
}