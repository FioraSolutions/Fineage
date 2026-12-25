using UnityEngine;

/// <summary>Loads indexed NPC prefab paths from Resources (no folder scans).</summary>
public static class NpcPrefabResources
{
    public static bool LooksLikeNpcPrefab(GameObject go)
    {
        if (go == null)
            return false;
        return go.GetComponentInChildren<NpcEntity>(true) != null
            || go.GetComponentInChildren<MonsterEntity>(true) != null;
    }

    public static GameObject LoadGameObject(string resourcesPathWithoutExtension)
    {
        if (string.IsNullOrEmpty(resourcesPathWithoutExtension))
            return null;
        GameObject loaded = Resources.Load<GameObject>(resourcesPathWithoutExtension);
        return LooksLikeNpcPrefab(loaded) ? loaded : null;
    }
}