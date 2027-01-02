using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Shipped <c>_Deco.bytes</c> must record a Resources mesh path for every official StaticMesh ref (#2016 root cause B).
/// </summary>
public sealed class L2DecoArchiveMeshResourceEditModeTests
{
    static readonly Regex DecoLayerLine = new Regex(@"^\s*DecoLayers\(", RegexOptions.Multiline);
    static readonly Regex StaticMeshRef = new Regex(@"StaticMesh=StaticMesh'([^']+)'");

    [Test]
    public void Shipped_archives_resolve_mesh_resource_for_every_official_StaticMesh()
    {
        string maps = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();

        foreach (string infoPath in Directory.GetFiles(maps, "TerrainInfo0.txt", SearchOption.AllDirectories))
        {
            string tileId = new DirectoryInfo(Path.GetDirectoryName(infoPath)).Parent.Name;
            if (!MapTileLoadPolicy.IsMapTileName(tileId))
                continue;

            int official = DecoLayerLine.Matches(File.ReadAllText(infoPath)).Count;
            if (official == 0)
                continue;

            string bytesPath = Path.Combine(maps, tileId, tileId + "_Deco.bytes");
            if (!File.Exists(bytesPath))
                continue;

            byte[] raw = File.ReadAllBytes(bytesPath);
            if (!L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error))
            {
                failures.Add(tileId + ": " + error);
                continue;
            }

            if (tile.Layers == null || tile.Layers.Length != official)
            {
                failures.Add(tileId + ": archive layer count " + (tile.Layers?.Length ?? 0) + " != official " + official);
                continue;
            }

            for (int i = 0; i < tile.Layers.Length; i++)
            {
                L2DecoLayerInput layer = tile.Layers[i];
                if (layer == null || string.IsNullOrEmpty(layer.MeshRef) || layer.MeshRef.IndexOf("None") >= 0)
                    continue;
                if (string.IsNullOrEmpty(layer.MeshResourcePath))
                {
                    failures.Add(tileId + " layer " + i + ": missing MeshResourcePath for " + layer.MeshRef);
                    continue;
                }

                string resourceRoot = Path.Combine(Application.dataPath, "Resources", layer.MeshResourcePath);
                bool prefab = File.Exists(resourceRoot + ".prefab");
                bool fbx = File.Exists(resourceRoot + ".fbx");
                if (!prefab && !fbx)
                {
                    failures.Add(tileId + " layer " + i + ": Resources/" + layer.MeshResourcePath
                        + " has no .prefab or .fbx on disk");
                }
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }
}