using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Original Interlude pawn <c>DrawScale</c> (UE2 actor display scale) per npc id. The npc id's Interlude
/// npcgrp <c>class</c> (docs/interlude-ref/dats/npcgrp.tsv) selects the pawn class, and the scale is that
/// class's defaultproperties <c>DrawScale</c> from the decompiled lineagenpc*.u / LineageMonster*.u /
/// LineageDeco.u; classes that do not override it carry the Engine.u/Actor.uc defaultproperties
/// <c>DrawScale=1</c>. Keyed by npc id, not by class name, because the runtime npcgrp is the Classic dump
/// (Npcgrp_Classic.txt) whose class names differ from Interlude for some ids (e.g. 20078 sylph vs
/// Interlude sylph_100_bi, DrawScale=2). Example: 31031 Broadcasting Tower,
/// lineagenpc.u/broadcasting_tower.uc:51 <c>DrawScale=3.0</c> (#2329).
/// Table: <c>Data/Meta/ue2-npc-drawscale.tsv</c> (npc_id, interlude_class, draw_scale, source).
/// </summary>
public static class Ue2NpcDrawScale
{
    public const string RelativePath = "Data/Meta/ue2-npc-drawscale.tsv";

    static readonly Dictionary<int, float> ByNpcId = new Dictionary<int, float>();
    static bool _loaded;

    /// <summary>
    /// Original DrawScale of npc <paramref name="npcId"/>. A missing table, a malformed row or an npc id
    /// without a row throws naming the npc id, its runtime class and the table path: no default scale.
    /// </summary>
    public static float Resolve(int npcId, string className)
    {
        EnsureLoaded();
        if (!ByNpcId.TryGetValue(npcId, out float scale))
            throw new InvalidOperationException(
                "[Ue2NpcDrawScale] npcId=" + npcId + " class=" + className + ": no DrawScale row in " + RelativePath);
        return scale;
    }

    static void EnsureLoaded()
    {
        if (_loaded)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
            throw new FileNotFoundException("[Ue2NpcDrawScale] missing table " + path, path);
        Parse(File.ReadAllLines(path), path);
        _loaded = true;
    }

    static void Parse(string[] lines, string path)
    {
        ByNpcId.Clear();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (i == 0 || line.Length == 0)
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length < 3
                || !int.TryParse(cols[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                || !float.TryParse(cols[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale)
                || !(scale > 0f))
                throw new InvalidDataException(
                    "[Ue2NpcDrawScale] " + path + ":" + (i + 1) + ": bad row '" + line + "'");
            ByNpcId[id] = scale;
        }
        if (ByNpcId.Count == 0)
            throw new InvalidDataException("[Ue2NpcDrawScale] " + path + " has no rows");
    }
}
