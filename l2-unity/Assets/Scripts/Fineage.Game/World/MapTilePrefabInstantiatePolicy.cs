/// <summary>
/// Which streamed map prefab parts use <see cref="UnityEngine.Object.InstantiateAsync"/>.
/// </summary>
public static class MapTilePrefabInstantiatePolicy
{
    public static bool PreferAsyncInstantiation(string part)
    {
        if (string.IsNullOrEmpty(part))
            return false;
        return part == "StaticMeshes" || part == "Brushes";
    }
}