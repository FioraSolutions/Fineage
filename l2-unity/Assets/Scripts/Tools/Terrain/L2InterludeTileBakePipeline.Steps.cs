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

    static readonly (L2InterludeBakeStep step, L2InterludeBakeStep[] requires)[] StepDependencies =
    {
        (
            L2InterludeBakeStep.GenerateStaticMeshScene,
            new[] { L2InterludeBakeStep.ImportStaticMeshes }
        ),
        (
            L2InterludeBakeStep.BindStaticMeshMaterials,
            new[] { L2InterludeBakeStep.GenerateStaticMeshScene }
        ),
        (
            L2InterludeBakeStep.StaticMeshColliders,
            new[] { L2InterludeBakeStep.GenerateStaticMeshScene }
        ),
        (
            L2InterludeBakeStep.WaterVolumes,
            new[] { L2InterludeBakeStep.GenerateStaticMeshScene }
        ),
        (
            L2InterludeBakeStep.BuildAmbientSounds,
            new[] { L2InterludeBakeStep.ImportAmbientSounds }
        ),
        (
            L2InterludeBakeStep.ConvertTerrainToMesh,
            new[] { L2InterludeBakeStep.GenerateTerrain }
        ),
        (
            L2InterludeBakeStep.GenerateDecoLayerMesh,
            new[] { L2InterludeBakeStep.GenerateTerrain, L2InterludeBakeStep.ConvertTerrainToMesh }
        ),
        (
            L2InterludeBakeStep.BuildTileScene,
            new[] { L2InterludeBakeStep.ConvertTerrainToMesh }
        ),
    };

    public static L2InterludeBakeStep ResolveStepsWithDependencies(L2InterludeBakeStep requested)
    {
        L2InterludeBakeStep expanded = requested;
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach ((L2InterludeBakeStep step, L2InterludeBakeStep[] requires) rule in StepDependencies)
            {
                if ((expanded & rule.step) == 0)
                    continue;
                foreach (L2InterludeBakeStep req in rule.requires)
                {
                    if ((expanded & req) != 0)
                        continue;
                    expanded |= req;
                    changed = true;
                }
            }
        }

        return expanded;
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

    public static string FormatStepRunStateLabel(L2InterludeTileBakeStepRunState state) =>
        state switch
        {
            L2InterludeTileBakeStepRunState.Succeeded => "succeeded",
            L2InterludeTileBakeStepRunState.Failed => "failed",
            _ => "skipped (not run)",
        };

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

                string line = "  " + ordered + ": " + FormatStepRunStateLabel(outcome.state);
                if (!string.IsNullOrEmpty(outcome.detail))
                    line += " (" + outcome.detail + ")";
                sb.AppendLine(line);
            }
        }

        if (includeEmittersDeferredLine)
            sb.AppendLine("emitters: not baked");
        return sb.ToString().TrimEnd();
    }
}
#endif