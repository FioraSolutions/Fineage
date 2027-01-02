using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Per-actor StaticMesh display / Lineage LOD flags derived from tile t3d dumps (#1688).
/// Built by <c>scripts/staticmesh_actor_render.py</c> into StreamingAssets.
/// </summary>
public static class L2StaticMeshRenderFlagsData
{
    public const string ActorsRelative = "Data/Meta/World/staticmesh-actor-render.tsv";

    public sealed class Actor
    {
        public string Tile;
        public string Name;
        public bool bUnlit;
        public bool bShadowCast;
        public bool bStaticLighting;
        public bool bIgnoredRange;
        public bool hasL2LodViewDuration;
        public float l2LodViewDuration;
        public bool hasL2CurrentLod;
        public int l2CurrentLod;
        public bool hasRangeForIgnoredRange;
        public float rangeForIgnoredRangeUu;
        public bool hasStaticMeshInstance;
    }

    static Dictionary<string, Dictionary<string, Actor>> _byTile;
    static Dictionary<string, Actor> _tilesScratch;

    public static bool TryGetActor(string tile, string actorName, out Actor actor)
    {
        EnsureLoaded();
        actor = null;
        if (tile == null || actorName == null)
            return false;
        return _byTile.TryGetValue(tile, out _tilesScratch)
            && _tilesScratch.TryGetValue(actorName, out actor);
    }

    public static IReadOnlyDictionary<string, Actor> ForTile(string tile)
    {
        EnsureLoaded();
        if (_byTile.TryGetValue(tile, out _tilesScratch))
            return _tilesScratch;
        return new Dictionary<string, Actor>(0);
    }

    static void EnsureLoaded()
    {
        if (_byTile != null)
            return;
        string path = Path.Combine(Application.streamingAssetsPath, ActorsRelative);
        if (!File.Exists(path))
        {
            Debug.LogError("[StaticMeshRender] render flags TSV missing at " + path);
            _byTile = new Dictionary<string, Dictionary<string, Actor>>(StringComparer.Ordinal);
            return;
        }
        Parse(File.ReadAllLines(path), path, out _byTile);
    }

    internal static void Parse(string[] lines, string source, out Dictionary<string, Dictionary<string, Actor>> byTile)
    {
        byTile = new Dictionary<string, Dictionary<string, Actor>>(StringComparer.Ordinal);
        if (lines == null || lines.Length == 0)
            throw new InvalidDataException(source + ": empty render flags TSV");

        string header = lines[0].Trim();
        const string expected = "tile\tactor\tbUnlit\tbShadowCast\tbStaticLighting\tbIgnoredRange\t"
            + "L2LodViewDuration\tL2CurrentLod\tRangeForIgnoredRange\thasStaticMeshInstance";
        if (header != expected)
            throw new InvalidDataException(source + ": unexpected header: " + header);

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0)
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length != 10)
                throw new InvalidDataException(source + ":" + (i + 1) + " expected 10 columns: " + line);

            var actor = new Actor
            {
                Tile = cells[0],
                Name = cells[1],
                bUnlit = cells[2] == "1",
                bShadowCast = cells[3] == "1",
                bStaticLighting = cells[4] == "1",
                bIgnoredRange = cells[5] == "1",
            };
            if (cells[6].Length > 0)
            {
                actor.hasL2LodViewDuration = true;
                actor.l2LodViewDuration = float.Parse(cells[6], CultureInfo.InvariantCulture);
            }
            if (cells[7].Length > 0)
            {
                actor.hasL2CurrentLod = true;
                actor.l2CurrentLod = int.Parse(cells[7], CultureInfo.InvariantCulture);
            }
            if (cells[8].Length > 0)
            {
                actor.hasRangeForIgnoredRange = true;
                actor.rangeForIgnoredRangeUu = float.Parse(cells[8], CultureInfo.InvariantCulture);
            }
            actor.hasStaticMeshInstance = cells[9] == "1";

            if (!byTile.TryGetValue(actor.Tile, out Dictionary<string, Actor> bucket))
                byTile[actor.Tile] = bucket = new Dictionary<string, Actor>(StringComparer.Ordinal);
            if (bucket.ContainsKey(actor.Name))
                throw new InvalidDataException(source + ":" + (i + 1) + " duplicate actor " + actor.Name);

            bucket[actor.Name] = actor;
        }
    }
}