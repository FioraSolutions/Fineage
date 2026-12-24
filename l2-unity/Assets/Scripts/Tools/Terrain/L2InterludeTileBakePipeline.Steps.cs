#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public enum L2InterludeTileBakeStepRunState
{
    SkippedNotRun,
    Succeeded,
    Failed,
}

public sealed class L2InterludeTileBakeStepOutcome
{
    public L2InterludeBakeStep step;
    public L2InterludeTileBakeStepRunState state;
    public string detail;
}

public sealed class L2InterludeTileBakeTrackedResult
{
    public string tileId;
    public bool success;
    public bool preflightFailed;
    public List<L2InterludeTileBakeStepOutcome> steps = new List<L2InterludeTileBakeStepOutcome>();
    public List<string> log = new List<string>();
}

public struct L2InterludeTileBakeTrackedOptions
{
    /// <summary>When true (unified CLI only), rebuild steps auto-add their downstream post-steps.</summary>
    public bool applyDownstreamInvalidation;
    /// <summary>When true, failed steps block downstream dependents; independent steps may continue.</summary>
    public bool unifiedCliFailureMode;
    /// <summary>When true, stop the tile on the first failed step (legacy callers).</summary>
    public bool stopOnFirstFailure;

    public static L2InterludeTileBakeTrackedOptions Legacy => new L2InterludeTileBakeTrackedOptions
    {
        applyDownstreamInvalidation = false,
        unifiedCliFailureMode = false,
        stopOnFirstFailure = true,
    };

    public static L2InterludeTileBakeTrackedOptions UnifiedCli => new L2InterludeTileBakeTrackedOptions
    {
        applyDownstreamInvalidation = true,
        unifiedCliFailureMode = true,
        stopOnFirstFailure = false,
    };
}

public static partial class L2InterludeTileBakePipeline
{
    public static readonly L2InterludeBakeStep[] CanonicalStepOrder =
    {
        L2InterludeBakeStep.ImportBrushTextures,
        L2InterludeBakeStep.ImportStaticMeshes,
        L2InterludeBakeStep.GenerateMaterials,
        L2InterludeBakeStep.GenerateStaticMeshScene,
        L2InterludeBakeStep.BindStaticMeshMaterials,
        L2InterludeBakeStep.StaticMeshColliders,
        L2InterludeBakeStep.WaterVolumes,
        L2InterludeBakeStep.GenerateTerrain,
        L2InterludeBakeStep.BuildBrushes,
        L2InterludeBakeStep.BuildSkyBackdrop,
        L2InterludeBakeStep.ImportAmbientSounds,
        L2InterludeBakeStep.BuildAmbientSounds,
        L2InterludeBakeStep.ConvertTerrainToMesh,
        L2InterludeBakeStep.GenerateDecoLayerMesh,
        L2InterludeBakeStep.BuildCameras,
        L2InterludeBakeStep.BuildTileScene,
    };

    static readonly (L2InterludeBakeStep producer, L2InterludeBakeStep[] downstream)[] DownstreamInvalidationRules =
    {
        (
            L2InterludeBakeStep.GenerateStaticMeshScene,
            new[]
            {
                L2InterludeBakeStep.BindStaticMeshMaterials,
                L2InterludeBakeStep.StaticMeshColliders,
                L2InterludeBakeStep.WaterVolumes,
            }
        ),
        (
            L2InterludeBakeStep.GenerateTerrain,
            new[]
            {
                L2InterludeBakeStep.ConvertTerrainToMesh,
                L2InterludeBakeStep.GenerateDecoLayerMesh,
            }
        ),
    };

    static readonly (L2InterludeBakeStep failed, L2InterludeBakeStep[] blocked)[] FailureDownstreamRules =
    {
        (
            L2InterludeBakeStep.ImportStaticMeshes,
            new[]
            {
                L2InterludeBakeStep.GenerateStaticMeshScene,
                L2InterludeBakeStep.BindStaticMeshMaterials,
                L2InterludeBakeStep.StaticMeshColliders,
                L2InterludeBakeStep.WaterVolumes,
            }
        ),
        (
            L2InterludeBakeStep.GenerateStaticMeshScene,
            new[]
            {
                L2InterludeBakeStep.BindStaticMeshMaterials,
                L2InterludeBakeStep.StaticMeshColliders,
                L2InterludeBakeStep.WaterVolumes,
            }
        ),
        (
            L2InterludeBakeStep.ImportAmbientSounds,
            new[] { L2InterludeBakeStep.BuildAmbientSounds }
        ),
        (
            L2InterludeBakeStep.GenerateTerrain,
            new[]
            {
                L2InterludeBakeStep.ConvertTerrainToMesh,
                L2InterludeBakeStep.GenerateDecoLayerMesh,
                L2InterludeBakeStep.BuildTileScene,
            }
        ),
        (
            L2InterludeBakeStep.ConvertTerrainToMesh,
            new[]
            {
                L2InterludeBakeStep.GenerateDecoLayerMesh,
                L2InterludeBakeStep.BuildTileScene,
            }
        ),
    };

    /// <summary>Unified CLI only: auto-add post-steps when a producer is rebuilt.</summary>
    public static L2InterludeBakeStep ApplyDownstreamInvalidation(L2InterludeBakeStep requested)
    {
        L2InterludeBakeStep expanded = requested;
        foreach ((L2InterludeBakeStep producer, L2InterludeBakeStep[] downstream) rule in DownstreamInvalidationRules)
        {
            if ((expanded & rule.producer) == 0)
                continue;
            foreach (L2InterludeBakeStep step in rule.downstream)
                expanded |= step;
        }

        return expanded;
    }

    [Obsolete("Use ApplyDownstreamInvalidation; prerequisite expansion is preflight-only.")]
    public static L2InterludeBakeStep ResolveStepsWithDependencies(L2InterludeBakeStep requested) =>
        ApplyDownstreamInvalidation(requested);

    public static void AccumulateDownstreamBlockedByFailure(
        L2InterludeBakeStep failedStep,
        HashSet<L2InterludeBakeStep> blocked)
    {
        foreach ((L2InterludeBakeStep failed, L2InterludeBakeStep[] steps) rule in FailureDownstreamRules)
        {
            if (failedStep != rule.failed)
                continue;
            foreach (L2InterludeBakeStep step in rule.steps)
                blocked.Add(step);
        }
    }

    public static bool TryParseStepList(string stepsCsv, out L2InterludeBakeStep steps, out string error)
    {
        steps = L2InterludeBakeStep.None;
        if (string.IsNullOrWhiteSpace(stepsCsv))
        {
            error = "empty step list";
            return false;
        }

        string[] parts = stepsCsv.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string token = parts[i].Trim();
            if (token.Length == 0)
                continue;
            if (!TryParseStepName(token, out L2InterludeBakeStep one, out error))
                return false;
            steps |= one;
        }

        if (steps == L2InterludeBakeStep.None)
        {
            error = "no recognized bake steps in: " + stepsCsv;
            return false;
        }

        error = null;
        return true;
    }

    public static bool TryParseStepName(string name, out L2InterludeBakeStep step, out string error)
    {
        step = L2InterludeBakeStep.None;
        if (string.IsNullOrWhiteSpace(name))
        {
            error = "empty step name";
            return false;
        }

        foreach (L2InterludeBakeStep value in Enum.GetValues(typeof(L2InterludeBakeStep)))
        {
            if (value is L2InterludeBakeStep.None or L2InterludeBakeStep.PerTileUnityPipeline or L2InterludeBakeStep.AllPerTile)
                continue;
            if (string.Equals(name, value.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                step = value;
                error = null;
                return true;
            }
        }

        error = "unrecognized bake step name: " + name;
        return false;
    }

    public static string FormatStepRunStateLabel(L2InterludeTileBakeStepOutcome outcome)
    {
        if (outcome.state == L2InterludeTileBakeStepRunState.Succeeded)
            return "succeeded";
        if (outcome.state == L2InterludeTileBakeStepRunState.Failed)
            return "failed";
        if (string.Equals(outcome.detail, "dependency failed", StringComparison.Ordinal))
            return "skipped (dependency failed)";
        return "skipped (not run)";
    }

    public static string FormatSummaryReport(
        IEnumerable<L2InterludeTileBakeTrackedResult> tileResults,
        bool includeEmittersDeferredLine = true)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== L2TileBakeCli summary ===");
        foreach (L2InterludeTileBakeTrackedResult tile in tileResults)
        {
            sb.AppendLine("tile=" + tile.tileId + " baked=" + (tile.success ? "yes" : "no"));
            if (tile.preflightFailed)
                sb.AppendLine("  preflight: failed");
            foreach (L2InterludeBakeStep ordered in CanonicalStepOrder)
            {
                L2InterludeTileBakeStepOutcome outcome = tile.steps.FirstOrDefault(s => s.step == ordered);
                if (outcome == null)
                {
                    sb.AppendLine("  " + ordered + ": skipped (not run)");
                    continue;
                }

                string line = "  " + ordered + ": " + FormatStepRunStateLabel(outcome);
                if (!string.IsNullOrEmpty(outcome.detail)
                    && outcome.state != L2InterludeTileBakeStepRunState.SkippedNotRun)
                {
                    line += " (" + outcome.detail + ")";
                }
                else if (outcome.state == L2InterludeTileBakeStepRunState.SkippedNotRun
                    && !string.Equals(outcome.detail, "dependency failed", StringComparison.Ordinal)
                    && !string.IsNullOrEmpty(outcome.detail))
                {
                    line += " (" + outcome.detail + ")";
                }

                sb.AppendLine(line);
            }
        }

        if (includeEmittersDeferredLine)
            sb.AppendLine("emitters: not baked");
        return sb.ToString().TrimEnd();
    }

    public static bool TryPreflightAllTiles(
        IEnumerable<string> tileIds,
        L2InterludeBakeStep steps,
        out string error)
    {
        foreach (string tileId in tileIds)
        {
            if (!TryPreflight(tileId, steps, out error))
                return false;
        }

        error = null;
        return true;
    }
}
#endif