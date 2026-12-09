#if (UNITY_EDITOR) 
using System.IO;
using UnityEditor;
using UnityEngine;

public class StaticMeshUtils {

    public static GameObject LoadMeshFromInfo(string info) {
        // Debug.Log(info);

        string meshPath = GetMeshPath(info);

        // try checking if prefab exists first
        string prefabPath = Path.Combine(Path.GetDirectoryName(meshPath), "Prefab", Path.GetFileNameWithoutExtension(meshPath) + ".prefab");

        if (File.Exists(prefabPath)) {
            return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        }
            
        return AssetDatabase.LoadAssetAtPath<GameObject>(meshPath);
    }

    public static string GetMeshPath(string value) {
        string[] folderTexture = L2MetaDataUtils.GetFolderAndFileFromInfo(value);
        return Path.Combine("Assets/Resources/Data/StaticMeshes", folderTexture[0], folderTexture[1] + ".fbx");
    }

    /// <summary>
    /// The tile's t3d. Located by <see cref="L2MetaDumpResolver"/>, which owns the question "which
    /// Meta placement dump does this tile have"; the retired <c>Meta/StaticMeshActor.json</c>
    /// sidecar has no accessor here because nothing may read it (#2064).
    /// </summary>
    public static string GetT3DPath(string mapName) {
        return L2InterludeMapPaths.T3dAssetPath(mapName);
    }
}
#endif
