#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Full per-tile Unity bake without the global material rebuild (new village tiles #2630).
/// Unity -batchmode -executeMethod L2InterludeTileBake2630Cli.RunCli
/// Env: FINEAGE_INTERLUDE_TILES=20_23,23_20
/// L2_UMODEL_EXPORT_DIR optional parent; falls back to &lt;repo&gt;/.work/umodel-export-&lt;tile&gt;
/// </summary>
public static class L2InterludeTileBake2630Cli
{
    static L2InterludeBakeStep ResolveSteps()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("FINEAGE_BAKE2630_TERRAIN_MESH_ONLY"), "1",
                StringComparison.Ordinal))
        {
            return L2InterludeBakeStep.ConvertTerrainToMesh | L2InterludeBakeStep.GenerateDecoLayerMesh;
        }

        if (string.Equals(Environment.GetEnvironmentVariable("FINEAGE_BAKE2630_TERRAIN_REBUILD"), "1",
                StringComparison.Ordinal))
        {
            return L2InterludeBakeStep.GenerateTerrain
                | L2InterludeBakeStep.ConvertTerrainToMesh
                | L2InterludeBakeStep.GenerateDecoLayerMesh;
        }

        return L2InterludeBakeStep.PerTileUnityPipeline;
    }

    public static void RunCli()
    {
        string raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES") ?? "20_23,23_20";
        var tiles = raw.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
        string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        bool ok = true;

        foreach (string tile in tiles)
        {
            ApplyUModelExportRoot(repo, tile);
            if (!string.IsNullOrEmpty(L2InterludeClientSettings.ClientRoot))
            {
                // Brush/sound steps read client packages from ClientRoot.
            }
            else
            {
                string client = Environment.GetEnvironmentVariable(L2InterludeClientSettings.EnvClientRoot);
                if (!string.IsNullOrEmpty(client))
                    L2InterludeClientSettings.ClientRoot = client;
            }

            L2InterludeTileBakeResult result = L2InterludeTileBakePipeline.RunSingleTile(tile, ResolveSteps());
            Debug.Log("[Bake2630] " + tile + " " + string.Join(" | ", result.log));
            if (!result.success)
            {
                ok = false;
                continue;
            }

            string colliderLog = L2InterludeStaticMeshColliders.Run(new List<string> { tile });
            Debug.Log("[Bake2630] colliders " + colliderLog);
            Debug.Log("[Bake2630] water " + L2InterludeWaterVolumes.Run(new List<string> { tile }));
            if (!L2InterludeTileSceneCli.BuildScene(tile))
                ok = false;
        }

        L2InterludeTileManifest.WriteToRepo(L2InterludeTileManifest.Build());
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void ApplyUModelExportRoot(string repoRoot, string tileId)
    {
        string export = Path.Combine(repoRoot, ".work", "umodel-export-" + tileId);
        if (!Directory.Exists(export))
            export = Path.GetFullPath(Path.Combine(repoRoot, "..", "Fineage", ".work", "umodel-export-" + tileId));
        string envExport = Environment.GetEnvironmentVariable(L2InterludeClientSettings.EnvUModelExportRoot);
        if (!Directory.Exists(export) && !string.IsNullOrEmpty(envExport))
            export = envExport;
        if (!Directory.Exists(export))
        {
            throw new DirectoryNotFoundException("[Bake2630] missing UModel export for " + tileId + " at " + export);
        }

        Environment.SetEnvironmentVariable(L2InterludeClientSettings.EnvUModelExportRoot, export);
        L2InterludeClientSettings.UModelExportRoot = export;
    }
}
#endif