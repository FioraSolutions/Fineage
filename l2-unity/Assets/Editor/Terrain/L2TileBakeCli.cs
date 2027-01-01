#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unified Interlude per-tile bake CLI (PR 1).
/// Unity -batchmode -quit -projectPath l2-unity -executeMethod L2TileBakeCli.Run
///   --tile 22_22 [--tile 22_23] [--steps ImportStaticMeshes,GenerateStaticMeshScene,...]
/// Omit <c>--steps</c> for <see cref="L2InterludeTileBakePipeline.FullPerTileCliSteps"/>.
/// Env: <c>L2_INTERLUDE_CLIENT_ROOT</c>, <c>L2_UMODEL_EXPORT_DIR</c> (same as legacy CLIs).
/// Terrain texture steps need a GPU; do not pass <c>-nographics</c> for full terrain bakes.
/// </summary>
public static class L2TileBakeCli
{
    public static void Run()
    {
        if (!L2TileBakeCliArgs.TryParse(Environment.GetCommandLineArgs(), out L2TileBakeCliArgs.ParseResult parsed, out string parseError)
            && !TryParseTilesFromEnvironment(out parsed, out parseError))
        {
            Debug.LogError("[L2TileBakeCli] argument error: " + parseError);
            EditorApplication.Exit(1);
            return;
        }

        ApplyEnvironmentSettings();
        L2FmodBakeGuidLookup.EnsureRegistered();

        if (parsed.utilityOnly)
        {
            AssetDatabase.SaveAssets();
            bool utilityOk = true;
            if (parsed.writeBaseline)
            {
                utilityOk = RunWriteBaselines(
                    parsed.tileIds, parsed.allowBrokenBaseline, out string writeReport, out bool writeOk);
                if (writeOk)
                    Debug.Log(writeReport);
                else
                {
                    Debug.LogError(writeReport);
                    utilityOk = false;
                }
            }

            if (parsed.validateOnly)
            {
                if (!RunStructuralValidation(parsed.tileIds, out string validateReport))
                {
                    Debug.LogError(validateReport);
                    utilityOk = false;
                }
                else
                {
                    Debug.Log(validateReport);
                }
            }

            EditorApplication.Exit(utilityOk ? 0 : 1);
            return;
        }

        L2InterludeBakeStep steps = parsed.hasSteps
            ? parsed.steps
            : L2InterludeTileBakePipeline.FullPerTileCliSteps;
        steps = L2InterludeTileBakePipeline.ApplyDownstreamInvalidation(steps);

        bool runGlobalMaterialsOnce = (steps & L2InterludeBakeStep.GenerateMaterials) != 0;
        L2InterludeBakeStep perTileSteps = runGlobalMaterialsOnce
            ? steps & ~L2InterludeBakeStep.GenerateMaterials
            : steps;

        if (perTileSteps == L2InterludeBakeStep.None && !runGlobalMaterialsOnce)
        {
            Debug.LogError("[L2TileBakeCli] no bake steps selected");
            EditorApplication.Exit(1);
            return;
        }

        if (perTileSteps != L2InterludeBakeStep.None
            && !L2InterludeTileBakePipeline.TryPreflightAllTiles(parsed.tileIds, perTileSteps, out string preflightError))
        {
            Debug.LogError("[L2TileBakeCli] preflight failed: " + preflightError);
            EditorApplication.Exit(1);
            return;
        }

        if (runGlobalMaterialsOnce)
        {
            try
            {
                L2InterludeTileBakePipeline.RunGlobalGenerateMaterials();
            }
            catch (Exception ex)
            {
                Debug.LogError("[L2TileBakeCli] GenerateMaterials failed: " + ex.Message);
                Debug.LogException(ex);
                EditorApplication.Exit(1);
                return;
            }
        }

        if (perTileSteps == L2InterludeBakeStep.None)
        {
            Debug.Log("=== L2TileBakeCli summary ===\nGenerateMaterials: succeeded (global only)\nemitters: not baked");
            EditorApplication.Exit(0);
            return;
        }

        var trackedResults = new List<L2InterludeTileBakeTrackedResult>();
        L2InterludeTileBakeTrackedOptions runOptions = L2InterludeTileBakeTrackedOptions.UnifiedCli;
        foreach (string tile in parsed.tileIds)
        {
            L2InterludeTileBatchWindow.RememberSelectedTile(tile);
            trackedResults.Add(L2InterludeTileBakePipeline.RunSingleTileTracked(
                tile, perTileSteps, runPreflight: false, runOptions));
        }

        string report = L2InterludeTileBakePipeline.FormatSummaryReport(trackedResults);
        Debug.Log(report);

        bool ok = trackedResults.All(r => r.success);
        if (ok)
        {
            try
            {
                foreach (L2InterludeTileBakeTrackedResult tile in trackedResults)
                {
                    string exportReport = L2InterludeTileBakePipeline.WriteExportReport(
                        tile.tileId, L2InterludeTileBakePipeline.ClassifyTileExports(tile.tileId));
                    Debug.Log("[L2TileBakeCli] export report " + tile.tileId + ": " + exportReport);
                }

                L2InterludeTileManifest.WriteToRepo(L2InterludeTileManifest.Build());
            }
            catch (Exception ex)
            {
                Debug.LogError("[L2TileBakeCli] post-run manifest/report failed: " + ex.Message);
                ok = false;
            }
        }

        AssetDatabase.SaveAssets();

        bool generatedTerrain = (steps & L2InterludeBakeStep.GenerateTerrain) != 0;
        if (ok && parsed.validateStructural)
        {
            if (!RunStructuralValidation(parsed.tileIds, out string validateReport, generatedTerrain))
            {
                Debug.LogError(validateReport);
                ok = false;
            }
            else
            {
                Debug.Log(validateReport);
            }
        }
        else if (ok && generatedTerrain)
        {
            // GenerateTerrain just wrote UnityTerrain/<tile>.asset in this invocation: TerrainLayer slots
            // with null diffuse are a hard error here (on committed data they are only a warning).
            foreach (string tile in parsed.tileIds)
            {
                L2TileBakeStructuralSnapshot snap = L2TileBakeStructuralSnapshot.Capture(tile);
                if (snap.terrainLayersWithNullDiffuse > 0)
                {
                    Debug.LogError("[TileBakeValidate] " + tile + ": terrainLayersWithNullDiffuse="
                        + snap.terrainLayersWithNullDiffuse + " of " + snap.terrainReferencedLayerCount
                        + " TerrainLayer slots right after GenerateTerrain; the generator must bind persistent diffuse textures");
                    ok = false;
                }
            }
        }

        EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool RunWriteBaselines(
        IEnumerable<string> tileIds,
        bool allowBrokenBaseline,
        out string report,
        out bool allOk)
    {
        var lines = new List<string> { "=== L2TileBakeCli write baseline ===" };
        allOk = true;
        foreach (string tile in tileIds)
        {
            if (!L2TileBakeRegressionValidator.TryWriteBaseline(
                    tile, out string tileReport, allowBrokenBaseline: allowBrokenBaseline))
            {
                allOk = false;
                lines.Add("tile=" + tile + " FAILED: " + tileReport);
            }
            else
            {
                lines.Add("tile=" + tile + " " + tileReport);
            }
        }

        report = string.Join("\n", lines);
        return allOk;
    }

    static bool RunStructuralValidation(IEnumerable<string> tileIds, out string report, bool terrainGeneratedInThisRun = false)
    {
        var lines = new List<string> { "=== L2TileBakeCli structural validation ===" };
        bool allOk = true;
        foreach (string tile in tileIds)
        {
            if (!L2TileBakeRegressionValidator.TryValidateTile(tile, out string tileReport, terrainGeneratedInThisRun: terrainGeneratedInThisRun))
            {
                allOk = false;
                lines.Add("tile=" + tile + " FAILED: " + tileReport);
            }
            else
            {
                lines.Add("tile=" + tile + " OK");
            }
        }

        report = string.Join("\n", lines);
        return allOk;
    }

    /// <summary>Unity may reject bare <c>--tile XX_YY</c> argv; env is the stable batchmode path.</summary>
    static bool TryParseTilesFromEnvironment(out L2TileBakeCliArgs.ParseResult parsed, out string error)
    {
        parsed = new L2TileBakeCliArgs.ParseResult();
        string raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        if (string.IsNullOrWhiteSpace(raw))
            raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILE");
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "missing --tile and neither FINEAGE_INTERLUDE_TILES nor FINEAGE_INTERLUDE_TILE is set";
            return false;
        }

        var synthetic = new List<string> { nameof(L2TileBakeCli) + ".dll" };
        foreach (string part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string id = part.Trim();
            if (id.Length == 0)
                continue;
            synthetic.Add("--tile");
            synthetic.Add(id);
        }

        if (synthetic.Count < 3)
        {
            error = "FINEAGE_INTERLUDE_TILE(S) did not yield any tile ids: " + raw;
            return false;
        }

        return L2TileBakeCliArgs.TryParse(synthetic.ToArray(), out parsed, out error);
    }

    static void ApplyEnvironmentSettings()
    {
        string clientRoot = Environment.GetEnvironmentVariable(L2InterludeClientSettings.EnvClientRoot);
        if (!string.IsNullOrEmpty(clientRoot))
            L2InterludeClientSettings.ClientRoot = clientRoot;

        string exportRoot = Environment.GetEnvironmentVariable(L2InterludeClientSettings.EnvUModelExportRoot);
        if (!string.IsNullOrEmpty(exportRoot))
            L2InterludeClientSettings.UModelExportRoot = exportRoot;
    }
}
#endif