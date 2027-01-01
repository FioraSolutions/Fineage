using System.Collections.Generic;
using UnityEngine;

public partial class SceneLoader
{
    bool _teleportStreamingHold;
    Vector3 _teleportFocalUnity;

    public void BeginTeleportStreamingHold(Vector3 destinationUnity)
    {
        _teleportStreamingHold = true;
        _teleportFocalUnity = destinationUnity;
        ResetFailedTilesForTeleportDestination(destinationUnity);
        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(destinationUnity);
        VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
        L2ZoneRender.SetActiveMap(VectorUtils.FormatSwMapName(tx, ty));
    }

    public void EndTeleportStreamingHold()
    {
        _teleportStreamingHold = false;
    }

    public bool IsTeleportDestinationCatalogGapAt(Vector3 unityPos) =>
        TeleportDestinationReadiness.HasPendingShipTileInSeamlessSet(unityPos, AppendSeamlessWanted);

    public bool AreSeamlessTilesReadyAt(Vector3 unityPos)
    {
        if (_streamingBusy)
            return false;

        if (!TeleportDestinationReadiness.AreSeamlessTilesReady(
                unityPos,
                _loadedTiles,
                AppendSeamlessWanted,
                CanLoadTile,
                GetTileLoadPhase))
            return false;

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(unityPos);
        VectorUtils.GetSwMapTile(l2, out int tx, out int ty);
        string standing = VectorUtils.FormatSwMapName(tx, ty);
        if (!CanLoadTile(standing))
        {
            if (MapTileCatalogGap.IsPendingInterludeShipTile(standing))
            {
                MapTileCatalogGap.LogShipTileMissingFromStreamingCatalogOnce(standing);
                return false;
            }

            return true;
        }

        if (_tileLoads.GetState(standing).CurrentPhase == MapTilePrefabTileLoadState.Phase.Failed)
            return true;

        if (!_loadedTiles.Contains(standing))
            return false;

        Vector3 reference = new Vector3(unityPos.x, unityPos.y, unityPos.z);
        if (WorldPlacement.TryResolveMeshY(reference, null, out _))
            return true;
        return WorldPlacement.HasAnyWalkableHit(reference);
    }

    MapTilePrefabTileLoadState.Phase GetTileLoadPhase(string tile) =>
        _tileLoads.GetState(tile).CurrentPhase;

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