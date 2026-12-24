#if UNITY_EDITOR
using System;
using System.Collections.Generic;

/// <summary>Pure argument parsing for <see cref="L2TileBakeCli"/> (testable without executing bake steps).</summary>
public static class L2TileBakeCliArgs
{
    public sealed class ParseResult
    {
        public List<string> tileIds = new List<string>();
        public bool hasSteps;
        public L2InterludeBakeStep steps;
    }

    /// <summary>
    /// <c>--tile</c> is required. Repeat <c>--tile XX_YY</c> or pass comma-separated ids in one value
    /// (<c>--tile 22_22,22_23</c>). <c>--steps</c> is optional; omit for full per-tile pipeline.
    /// </summary>
    public static bool TryParse(string[] args, out ParseResult result, out string error)
    {
        result = new ParseResult();
        if (args == null || args.Length == 0)
        {
            error = "no command-line arguments";
            return false;
        }

        var tiles = new List<string>();
        string stepsCsv = null;
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--tile", StringComparison.Ordinal))
            {
                if (i + 1 >= args.Length)
                {
                    error = "--tile requires a value";
                    return false;
                }

                AppendTiles(tiles, args[++i]);
                continue;
            }

            if (string.Equals(arg, "--steps", StringComparison.Ordinal))
            {
                if (i + 1 >= args.Length)
                {
                    error = "--steps requires a comma-separated step list";
                    return false;
                }

                stepsCsv = args[++i];
                continue;
            }

            if (arg.StartsWith("--tile=", StringComparison.Ordinal))
            {
                AppendTiles(tiles, arg.Substring("--tile=".Length));
                continue;
            }

            if (arg.StartsWith("--steps=", StringComparison.Ordinal))
            {
                stepsCsv = arg.Substring("--steps=".Length);
                continue;
            }
        }

        if (tiles.Count == 0)
        {
            error = "missing required --tile (one or more map ids)";
            return false;
        }

        result.tileIds = tiles;
        if (!string.IsNullOrWhiteSpace(stepsCsv))
        {
            if (!L2InterludeTileBakePipeline.TryParseStepList(stepsCsv, out L2InterludeBakeStep parsed, out error))
                return false;
            result.hasSteps = true;
            result.steps = parsed;
        }
        else
        {
            result.hasSteps = false;
            result.steps = L2InterludeTileBakePipeline.FullPerTileCliSteps;
        }

        error = null;
        return true;
    }

    static void AppendTiles(List<string> tiles, string raw)
    {
        foreach (string part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string id = part.Trim();
            if (id.Length == 0)
                continue;
            if (!tiles.Contains(id, StringComparer.Ordinal))
                tiles.Add(id);
        }
    }
}
#endif