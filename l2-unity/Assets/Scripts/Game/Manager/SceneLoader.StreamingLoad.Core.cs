using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

public partial class SceneLoader
{
    private void Update()
    {
        PlayerController player = ControllerPacketServices.Player ?? WorldApplyPacketServices.Player;
        if (!_worldStreaming || _streamingBusy || player == null)
        {
            return;
        }

        Vector3 sampleUnity = MapTileStreamingFocal.Resolve(
            player.transform.position,
            _teleportStreamingHold,
            _teleportFocalUnity);
        Vector3 l2Pos = VectorUtils.ConvertPosUnityToL2j(sampleUnity);
        int standX;
        int standY;
        VectorUtils.GetSwMapTile(l2Pos, out standX, out standY);
        string standing = VectorUtils.FormatSwMapName(standX, standY);
        L2ZoneRender.SetActiveMap(standing);
        List<string> wanted = ResolveSeamlessTiles(l2Pos);
        if (wanted.Count == 0)
        {
            return;
        }

        if (!CanLoadTile(standing))
        {
            LogMissingStandingTileOnce(standing);
        }
        else
        {
            _lastMissingStandingTile = null;
        }

        ResetFailedOutsideWantedIfChanged(wanted);

        for (int i = 0; i < wanted.Count; i++)
        {
            string tile = wanted[i];
            MapTilePrefabTileLoadState.Phase phase = _tileLoads.GetState(tile).CurrentPhase;
            if (!MapTileStreamingAvailability.ShouldScheduleLoad(tile, _loadedTiles, CanLoadTile, phase))
                continue;

            StartCoroutine(EventLoadSWMap(tile));
            return;
        }

        foreach (string loaded in _loadedTiles)
        {
            if (wanted.Contains(loaded))
            {
                continue;
            }

            StartCoroutine(UnloadSWMap(loaded));
            return;
        }
    }

    private List<string> ResolveSeamlessTiles(Vector3 l2Pos)
    {
        int tileX;
        int tileY;
        VectorUtils.GetSwMapTile(l2Pos, out tileX, out tileY);

        List<string> wanted = new List<string>();
        AddTile(wanted, tileX, tileY);

        Geodata geodata = WorldPacketServices.Geodata;
        string standing = VectorUtils.FormatSwMapName(tileX, tileY);
        float mapSize;
        string mapSizeSource;
        if (geodata != null)
        {
            mapSize = geodata.MapSize;
            mapSizeSource = "Geodata.MapSize (WorldPacketServices.Geodata)";
        }
        else
        {
            mapSize = MapTileLoadPolicy.DefaultGeodataMapSizeUu;
            mapSizeSource =
                "Geodata._mapSize default ("
                + MapTileLoadPolicy.DefaultGeodataMapSizeUu
                + ") when WorldPacketServices.Geodata is null";
        }

        float tilePreloadUu = VisibilityTerrainRegistry.TilePreloadDistanceUu;
        if (tilePreloadUu <= 0f)
            tilePreloadUu = _tilePreloadDistance;
        float edge = MapTileLoadPolicy.SeamlessPreloadEdgeFraction(
            tilePreloadUu,
            mapSize,
            standing,
            mapSizeSource);
        float fx = l2Pos.x / VectorUtils.SwTileSizeUu - Mathf.Floor(l2Pos.x / VectorUtils.SwTileSizeUu);
        float fy = l2Pos.y / VectorUtils.SwTileSizeUu - Mathf.Floor(l2Pos.y / VectorUtils.SwTileSizeUu);

        int dx = 0;
        int dy = 0;
        if (fx < edge)
        {
            dx = -1;
        }
        else if (fx > 1f - edge)
        {
            dx = 1;
        }

        if (fy < edge)
        {
            dy = -1;
        }
        else if (fy > 1f - edge)
        {
            dy = 1;
        }

        if (dx != 0)
        {
            AddTile(wanted, tileX + dx, tileY);
        }

        if (dy != 0)
        {
            AddTile(wanted, tileX, tileY + dy);
        }

        if (dx != 0 && dy != 0)
        {
            AddTile(wanted, tileX + dx, tileY + dy);
        }

        return wanted;
    }
}
