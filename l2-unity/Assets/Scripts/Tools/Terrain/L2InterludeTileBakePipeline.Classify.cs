#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class L2InterludeTileBakePipeline
{
    /// <summary>Repo root, from the Unity project folder (<c>l2-unity/Assets</c> -> <c>l2-unity</c> -> repo).</summary>
    public static string RepositoryRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    /// <summary>
    /// Classifies every export of the tile's original package and returns the verdicts.
    /// The tile is the world input: <c>Lobby.unr</c> for <c>l2_lobby</c>, <c>maps/&lt;id&gt;.unr</c>
    /// otherwise (<see cref="L2InterludeWorldTileCatalog"/>). A missing dump or an unknown class is
    /// a hard error, never a skip.
    /// </summary>
    public static L2WorldBakeClassificationResult ClassifyTileExports(string tileId)
    {
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(tileId, RepositoryRoot);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);

        L2WorldBakeInputs inputs = L2WorldBakeInputs.Load(
            L2InterludeMapPaths.T3dAbsolutePath(tileId),
            L2InterludeMapPaths.TerrainInfo0AbsolutePath(tileId));

        return L2WorldExportClassifier.Classify(package, inputs);
    }

    /// <summary>
    /// Writes the committed per-export report for this tile
    /// (<c>docs/interlude-ref/world/exports/&lt;package&gt;.exports.tsv.gz</c>). The report is the reviewable
    /// record; the bake itself only reads the dump through the classifier.
    /// </summary>
    public static string WriteExportReport(string tileId, L2WorldBakeClassificationResult result)
    {
        string path = L2WorldExportReport.ReportPath(RepositoryRoot, result.Package);
        L2WorldExportReport.Save(path, result, result.Terrain);
        return path;
    }

    /// <summary>
    /// Diagnostics for a classified tile. Invalid sources and bake-input gaps are errors naming
    /// package/export/class/property/reference; deferred classes are listed with their reason.
    /// </summary>
    static void LogClassification(string tileId, L2WorldBakeClassificationResult result, L2InterludeTileBakeResult log)
    {
        log.log.Add("classify " + result.Package + ": " + result.Records.Count + " exports, "
            + result.Count(L2WorldExportResolution.Reconstructed) + " reconstructed, "
            + result.Count(L2WorldExportResolution.IntentionallyUnsupported) + " unsupported, "
            + result.Count(L2WorldExportResolution.NotInMap) + " not-in-map, "
            + result.Count(L2WorldExportResolution.InvalidSource) + " invalid, "
            + (result.Succeeded ? "tile OK" : "tile FAIL: " + result.FailureReason()));

        if (result.Terrain != null)
        {
            log.log.Add("terrain TerrainMap=" + result.Terrain.TerrainMapReference
                + " (" + result.Terrain.TerrainMapKind + ") height=" + result.Terrain.HeightBmpPath);
        }

        var unsupportedByClass = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < result.Records.Count; i++)
        {
            L2WorldExportClassification record = result.Records[i];
            if (record.Resolution != L2WorldExportResolution.IntentionallyUnsupported)
                continue;
            unsupportedByClass.TryGetValue(record.ObjectClass, out int count);
            unsupportedByClass[record.ObjectClass] = count + 1;
        }

        var classes = new List<string>(unsupportedByClass.Keys);
        classes.Sort(StringComparer.Ordinal);
        for (int i = 0; i < classes.Count; i++)
        {
            log.log.Add("unsupported " + classes[i] + " x" + unsupportedByClass[classes[i]]
                + ": " + ReasonOf(result, classes[i]));
        }

        // Objects the map legitimately does not contain (editor-deleted, or a None placement
        // property) are normal UE2 state, so this is a count, not an error.
        int notInMap = result.Count(L2WorldExportResolution.NotInMap);
        if (notInMap > 0)
        {
            log.log.Add("not in map " + notInMap + " object(s): editor-deleted or class-default None "
                + "(no sound cue, CSG_Active brush); the map does not contain them (not an error)");
        }

        int invalidLogged = 0;
        for (int i = 0; i < result.Records.Count; i++)
        {
            L2WorldExportClassification record = result.Records[i];
            if (record.Resolution != L2WorldExportResolution.InvalidSource)
                continue;
            Debug.LogError("[Interlude bake] " + tileId + " invalid source: " + record.ToLine());
            if (invalidLogged < 10)
                log.log.Add("invalid: " + record.ToLine());
            invalidLogged++;
        }

        if (result.InputGaps.Count > 0)
        {
            L2WorldBakeInputGap first = result.InputGaps[0];
            string report = L2WorldExportReport.ReportPath(RepositoryRoot, result.Package);
            Debug.LogError("[Interlude bake] " + tileId + " (" + result.Package + "): "
                + result.InputGaps.Count + " reconstructed export(s) have no bake input. First: export "
                + first.ExportIndex + " (" + first.ObjectClass + " " + first.Name + ") property="
                + (string.IsNullOrEmpty(first.Property) ? "-" : first.Property) + " reference="
                + (string.IsNullOrEmpty(first.Reference) ? "-" : first.Reference) + " reason=" + first.Reason
                + ". Report: " + report
                + ". Regenerate Meta from the lossless dump, then rerun the bake.");
            log.log.Add("input gaps: " + result.InputGaps.Count + " (see " + report + ")");
        }
    }

    static string ReasonOf(L2WorldBakeClassificationResult result, string objectClass)
    {
        for (int i = 0; i < result.Records.Count; i++)
        {
            L2WorldExportClassification record = result.Records[i];
            if (record.Resolution == L2WorldExportResolution.IntentionallyUnsupported
                && string.Equals(record.ObjectClass, objectClass, StringComparison.Ordinal))
            {
                return record.Reason;
            }
        }

        return string.Empty;
    }
}
#endif
