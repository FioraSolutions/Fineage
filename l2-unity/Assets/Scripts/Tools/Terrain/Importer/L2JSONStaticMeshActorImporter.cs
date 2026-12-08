#if (UNITY_EDITOR) 
using System.IO;
using UnityEngine;

public class L2JSONStaticMeshActorImporter {
    /// <summary>
    /// Builds a mesh actor set from the tile's t3d, the one Meta placement dump the resolver
    /// hands out. The retired <c>Meta/StaticMeshActor.json</c> reader is gone with the file (#2064).
    /// </summary>
    public static L2StaticMeshActor GetL2StaticMeshActor(string mapName) {
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(mapName);
        if (!File.Exists(t3dPath)) {
            Debug.LogError("[StaticMesh] tile " + mapName + " has no t3d at " + t3dPath
                + "; nothing places its static meshes.");
            return null;
        }

        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3dPath);
        return new L2StaticMeshActor {
            x = 0f,
            y = 0f,
            z = 0f,
            staticMeshes = info.staticMeshes,
        };
    }
}
#endif