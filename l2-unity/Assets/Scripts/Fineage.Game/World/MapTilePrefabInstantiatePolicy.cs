using System;

/// <summary>
/// Which streamed map prefab parts use <see cref="UnityEngine.Object.InstantiateAsync"/>.
/// Resource paths use short root names (<c>StaticMeshes</c>, <c>Brushes</c>) per
/// <see cref="MapTilePrefabInstantiationOrder.PrefabParts"/>.
/// </summary>
public static class MapTilePrefabInstantiatePolicy
{
    public const string StaticMeshesPartName = "StaticMeshes";
    public const string BrushesPartName = "Brushes";

    public static bool PreferAsyncInstantiation(string part) => IsMandatoryColliderPart(part);

    public static bool IsMandatoryColliderPart(string part)
    {
        if (string.IsNullOrEmpty(part))
            return false;
        return MatchesPartName(part, StaticMeshesPartName)
            || MatchesPartName(part, BrushesPartName);
    }

    public static bool MatchesPartName(string part, string canonicalName)
    {
        if (string.Equals(part, canonicalName, StringComparison.Ordinal))
            return true;
        return part.EndsWith("_" + canonicalName, StringComparison.Ordinal);
    }
}