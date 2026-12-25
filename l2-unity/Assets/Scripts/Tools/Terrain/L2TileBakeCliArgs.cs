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
        public bool validateStructural;
        public bool validateOnly;
        public bool writeBaseline;
        public bool allowBrokenBaseline;
        /// <summary><c>--validate-only</c> or <c>--write-baseline</c> without <c>--steps</c> (no tile bake).</summary>
        public bool utilityOnly;
    }

    static readonly string[] KnownBakeFlags =
    {
        "--tile",
        "--steps",
        "--validate",
        "--validate-only",
        "--write-baseline",
        "--allow-broken-baseline",
    };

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
        bool stepsFlagSeen = false;
        bool validateStructural = false;
        bool validateOnly = false;
        bool writeBaseline = false;
        bool allowBrokenBaseline = false;
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--allow-broken-baseline", StringComparison.Ordinal))
            {
                allowBrokenBaseline = true;
                continue;
            }

            if (string.Equals(arg, "--validate", StringComparison.Ordinal))
            {
                validateStructural = true;
                continue;
            }

            if (string.Equals(arg, "--validate-only", StringComparison.Ordinal))
            {
                validateStructural = true;
                validateOnly = true;
                continue;
            }

            if (string.Equals(arg, "--write-baseline", StringComparison.Ordinal))
            {
                writeBaseline = true;
                continue;
            }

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
                stepsFlagSeen = true;
                if (i + 1 >= args.Length)
                {
                    error = "--steps requires a comma-separated step list";
                    return false;
                }

                stepsCsv = args[++i];
                if (string.IsNullOrWhiteSpace(stepsCsv))
                {
                    error = "--steps requires a non-empty step list";
                    return false;
                }

                continue;
            }

            if (arg.StartsWith("--tile=", StringComparison.Ordinal))
            {
                AppendTiles(tiles, arg.Substring("--tile=".Length));
                continue;
            }

            if (arg.StartsWith("--steps=", StringComparison.Ordinal))
            {
                stepsFlagSeen = true;
                stepsCsv = arg.Substring("--steps=".Length);
                if (string.IsNullOrWhiteSpace(stepsCsv))
                {
                    error = "--steps requires a non-empty step list";
                    return false;
                }

                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal) && !IsKnownUnityInternalFlag(arg))
            {
                error = "unknown argument: " + arg;
                return false;
            }
        }

        if (tiles.Count == 0)
        {
            error = "missing required --tile (one or more map ids)";
            return false;
        }

        if (validateOnly && stepsFlagSeen)
        {
            error = "--validate-only cannot be combined with --steps";
            return false;
        }

        if (writeBaseline && stepsFlagSeen)
        {
            error = "--write-baseline cannot be combined with --steps";
            return false;
        }

        result.tileIds = tiles;
        result.validateStructural = validateStructural;
        result.validateOnly = validateOnly;
        result.writeBaseline = writeBaseline;
        result.allowBrokenBaseline = allowBrokenBaseline;
        result.utilityOnly = !stepsFlagSeen && (validateOnly || writeBaseline);
        if (result.utilityOnly)
        {
            result.hasSteps = true;
            result.steps = L2InterludeBakeStep.None;
            error = null;
            return true;
        }

        if (stepsFlagSeen || !string.IsNullOrWhiteSpace(stepsCsv))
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

    static bool IsKnownUnityInternalFlag(string arg)
    {
        if (string.Equals(arg, "-batchmode", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-quit", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-nographics", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-projectPath", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-executeMethod", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-logFile", StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (string known in KnownBakeFlags)
        {
            if (arg.StartsWith(known + "=", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    static void AppendTiles(List<string> tiles, string raw)
    {
        foreach (string part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string id = part.Trim();
            if (id.Length == 0)
                continue;
            if (!tiles.Contains(id))
                tiles.Add(id);
        }
    }
}
#endif