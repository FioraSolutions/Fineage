using System.Collections.Generic;
using UnityEngine;

public partial class SceneLoader
{
    bool _teleportStreamingHold;
    Vector3 _teleportFocalUnity;

    public bool TeleportStreamingHoldActive => _teleportStreamingHold;

    public Vector3 TeleportStreamingFocal => _teleportFocalUnity;

    public void BeginTeleportStreamingHold(Vector3 destinationUnity)
    {
        _teleportStreamingHold = true;
        _teleportFocalUnity = destinationUnity;
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(destinationUnity);
        VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
        L2ZoneRender.SetActiveMap(VectorUtils.FormatSwMapName(tx, ty));
    }

    public void EndTeleportStreamingHold()
    {
        _teleportStreamingHold = false;
    }

    public bool AreSeamlessTilesReadyAt(Vector3 unityPos)
    {
        return TeleportDestinationReadiness.AreSeamlessTilesReady(
            unityPos,
            _loadedTiles,
            AppendSeamlessWanted,
            CanLoadTile);
    }

    void AppendSeamlessWanted(Vector3 l2Pos, List<string> wanted)
    {
        List<string> tiles = ResolveSeamlessTiles(l2Pos);
        for (int i = 0; i < tiles.Count; i++)
        {
            if (!wanted.Contains(tiles[i]))
                wanted.Add(tiles[i]);
        }
    }
}