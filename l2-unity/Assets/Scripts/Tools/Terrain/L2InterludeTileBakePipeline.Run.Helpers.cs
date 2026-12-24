#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class L2InterludeTileBakePipeline
{
    public static L2InterludeTileBakeResult RunSingleTile(string tileId, L2InterludeBakeStep steps)
    {
        L2InterludeTileBakeTrackedResult tracked = RunSingleTileTracked(tileId, steps, runPreflight: false);
        return new L2InterludeTileBakeResult
        {
            tileId = tracked.tileId,
            success = tracked.success,
            log = tracked.log,
        };
    }
}
#endif
