#if UNITY_EDITOR
using System.IO;
using UnityEngine;

/// <summary>
/// Builds the tile's static mesh actor set from the t3d the resolver hands out. Named for the
/// format it reads: the retired <c>Meta/StaticMeshActor.json</c> reader is gone with the file
/// (#2064), so a *JSON* importer name would describe a format no tile carries any more.
/// </summary>
public class L2T3dStaticMeshActorImporter
{
    /// <summary>
    /// Reads the tile's actors from its <c>Meta/&lt;tile&gt;.t3d</c>. A tile without the dump is a
    /// missing bake input, not an empty level: it throws naming the tile and the path it expected
    /// instead of placing nothing.
    /// </summary>
    public static L2StaticMeshActor GetL2StaticMeshActor(string mapName)
    {
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(mapName);
        if (!File.Exists(t3dPath))
        {
            throw new FileNotFoundException(
                "tile '" + mapName + "' has no Meta placement dump at '" + t3dPath
                + "'. Every baked tile keeps its actors in Meta/<tile>.t3d (#2064).",
                t3dPath);
        }

        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3dPath);
        return new L2StaticMeshActor
        {
            // A t3d stores world-space actor locations, so the actor set has no tile origin of its
            // own: the retired JSON sidecar carried one, the t3d never does. Zero here means "no
            // extra shift", and every consumer adds it to already-absolute coordinates.
            x = 0f,
            y = 0f,
            z = 0f,
            staticMeshes = info.staticMeshes,
        };
    }
}
#endif
