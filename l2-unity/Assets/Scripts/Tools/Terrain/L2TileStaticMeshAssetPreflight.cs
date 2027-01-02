#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Ensures every StaticMeshActor on a tile t3d resolves to a Unity asset before bake/import writes.
/// </summary>
public static class L2TileStaticMeshAssetPreflight
{
    /// <summary>
    /// Logs one <see cref="Debug.LogError"/> per missing actor mesh, then returns false.
    /// </summary>
    public static bool TryValidateUnityAssets(string tileId, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(tileId))
        {
            error = "tile id is empty";
            return false;
        }

        string t3dPath = StaticMeshUtils.GetT3DPath(tileId);
        if (!File.Exists(t3dPath))
        {
            error = "[StaticMesh] preflight " + tileId + ": missing t3d at '" + t3dPath + "'";
            Debug.LogError(error);
            return false;
        }

        L2TerrainInfo parsed = L2T3DInfoParser.LoadStaticMeshInfo(t3dPath);
        if (parsed == null || parsed.staticMeshes == null)
        {
            error = "[StaticMesh] preflight " + tileId + ": could not parse StaticMeshActors from '" + t3dPath + "'";
            Debug.LogError(error);
            return false;
        }

        int missingCount = 0;
        foreach (L2StaticMesh actor in parsed.staticMeshes)
        {
            if (actor == null || string.IsNullOrEmpty(actor.staticMesh))
                continue;
            if (UnityStaticMeshAssetExists(actor.staticMesh))
                continue;

            missingCount++;
            string meshPath = StaticMeshUtils.GetMeshPath(actor.staticMesh);
            string who = string.IsNullOrEmpty(actor.actorName) ? "StaticMeshActor" : actor.actorName;
            Debug.LogError("[StaticMesh] tile " + tileId + " actor " + who + " missing Unity asset for "
                + actor.staticMesh + " at " + meshPath);
        }

        if (missingCount == 0)
            return true;

        error = "[StaticMesh] preflight " + tileId + ": " + missingCount
            + " StaticMesh actor(s) reference missing Unity assets under Assets/Resources/Data/StaticMeshes";
        return false;
    }

    public static void ValidateUnityAssetsOrThrow(string tileId)
    {
        if (!TryValidateUnityAssets(tileId, out string error))
            throw new System.InvalidOperationException(error);
    }

    /// <summary>
    /// Same resolution as runtime load and <c>TerrainDecoGapExpectations</c>: case-sensitive
    /// <c>StaticMeshes/&lt;package&gt;/&lt;name&gt;.fbx</c> or <c>Prefab/&lt;name&gt;.prefab</c>.
    /// </summary>
    public static bool UnityStaticMeshAssetExists(string meshRef)
    {
        if (string.IsNullOrEmpty(meshRef) || meshRef.IndexOf("None", System.StringComparison.Ordinal) >= 0)
            return false;

        string[] folderFile = L2MetaDataUtils.GetFolderAndFileFromInfo(meshRef);
        if (folderFile == null || folderFile.Length < 2
            || string.IsNullOrEmpty(folderFile[0]) || string.IsNullOrEmpty(folderFile[1]))
            return false;

        string meshName = folderFile[1];
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fbxRel = "Assets/Resources/Data/StaticMeshes/" + folderFile[0] + "/" + meshName + ".fbx";
        L2AssetPathCase.Resolve(projectRoot, fbxRel, out bool fbxExists);
        if (fbxExists)
            return true;
        string prefabRel = "Assets/Resources/Data/StaticMeshes/" + folderFile[0] + "/Prefab/" + meshName + ".prefab";
        L2AssetPathCase.Resolve(projectRoot, prefabRel, out bool prefabExists);
        return prefabExists;
    }
}
#endif