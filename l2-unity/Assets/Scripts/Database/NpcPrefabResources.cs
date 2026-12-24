using System;
using UnityEngine;

/// <summary>
/// Loads NPC prefabs from extensionless Resources paths when a same-stem model file may coexist.</summary>
public static class NpcPrefabResources
{
    public static bool LooksLikeNpcPrefab(GameObject go)
    {
        if (go == null)
            return false;
        return go.GetComponent<NpcEntity>() != null || go.GetComponent<MonsterEntity>() != null;
    }

    public static GameObject LoadGameObject(string resourcesPathWithoutExtension)
    {
        if (string.IsNullOrEmpty(resourcesPathWithoutExtension))
            return null;

        GameObject direct = Resources.Load<GameObject>(resourcesPathWithoutExtension);
        if (LooksLikeNpcPrefab(direct))
            return direct;

        int slash = resourcesPathWithoutExtension.LastIndexOf('/');
        if (slash >= 0)
        {
            string folder = resourcesPathWithoutExtension.Substring(0, slash);
            string stem = resourcesPathWithoutExtension.Substring(slash + 1);
            GameObject[] all = Resources.LoadAll<GameObject>(folder);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject candidate = all[i];
                    if (candidate == null)
                        continue;
                    if (!string.Equals(candidate.name, stem, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (LooksLikeNpcPrefab(candidate))
                        return candidate;
                }
            }
        }

        return direct;
    }
}