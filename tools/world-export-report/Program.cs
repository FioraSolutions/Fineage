using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

/// <summary>
/// Writes (and verifies) the committed per-export verdict reports under
/// <c>l2-unity/docs/interlude-ref/world/exports/</c>. Runs without Unity: the classifier source is
/// the same <c>Fineage.Domain/World</c> code the editor bake calls, so a report cannot disagree
/// with the bake.
///
///   --write          classify every tile and rewrite its report
///   --check          fail when a committed report is not the dump's classification (CI gate)
///   --tile &lt;id&gt;    restrict to one tile
///   --print &lt;id&gt;    print the human-readable report to stdout
/// </summary>
public static class Program
{
    const int ExitUsage = 2;
    const int ExitMismatch = 1;

    /// <summary>Bake tiles present in the repo, plus the Env package the login uses.</summary>
    static string[] RepoTiles(string repoRoot)
    {
        string maps = Path.Combine(repoRoot, "l2-unity", "Assets", "Resources", "Data", "Maps");
        var tiles = new List<string>();
        if (!Directory.Exists(maps))
            throw new DirectoryNotFoundException("missing tile root: " + maps);

        foreach (string dir in Directory.GetDirectories(maps))
        {
            string name = Path.GetFileName(dir);
            if (name == "Meta")
                continue;
            tiles.Add(name);
        }

        tiles.Sort(StringComparer.Ordinal);
        return tiles.ToArray();
    }

    static L2WorldBakeClassificationResult ClassifyTile(
        string repoRoot,
        string tileId,
        out L2WorldTilePackage tile,
        out L2WorldBakeInputs inputs)
    {
        tile = L2InterludeWorldTileCatalog.Resolve(tileId, repoRoot);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);

        // One input factory shared with the editor bake and the tests, so a report can never be
        // judged against a different bake input than the bake itself parses.
        inputs = L2WorldBakeInputs.ForTile(repoRoot, tileId);

        return L2WorldExportClassifier.Classify(package, inputs);
    }

    public static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException
                                       or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine("world-export-report: " + ex.Message);
            return ExitUsage;
        }
    }

    static int Run(string[] args)
    {
        string repoRoot = RepoRoot();
        bool write = args.Contains("--write");
        bool check = args.Contains("--check");
        string only = ValueOf(args, "--tile");
        string print = ValueOf(args, "--print");

        if (!write && !check && print == null)
        {
            Console.Error.WriteLine("world-export-report: pass --write, --check or --print <tile>");
            return ExitUsage;
        }

        if (print != null)
        {
            L2WorldBakeClassificationResult printed = ClassifyTile(repoRoot, print, out _, out _);
            Console.Out.Write(L2WorldExportClassifier.Format(printed));
            return 0;
        }

        string[] tiles = only != null ? new[] { only } : RepoTiles(repoRoot);
        int mismatches = 0;
        int gapExports = 0;
        int tilesWithGaps = 0;
        int tilesSucceeded = 0;
        var failures = new List<string>();

        foreach (string tileId in tiles)
        {
            L2WorldBakeClassificationResult result = ClassifyTile(repoRoot, tileId, out _, out _);
            string path = L2WorldExportReport.ReportPath(repoRoot, result.Package);

            if (result.Succeeded)
                tilesSucceeded++;
            else
                failures.Add(result.Package + ": " + result.FailureReason());

            if (result.InputGaps.Count > 0)
            {
                gapExports += result.InputGaps.Count;
                tilesWithGaps++;
                // Recorded in the report (§ "never skip silently"); the count is the drift signal
                // for tiles whose Meta predates the lossless dump. Lobby must stay at zero and the
                // domain tests assert that.
                Console.Out.WriteLine("gap " + result.Package + ": " + result.InputGaps.Count
                    + " reconstructed live export(s) have no bake input, first: "
                    + result.InputGaps[0].ObjectClass + " " + result.InputGaps[0].Name
                    + " (" + result.InputGaps[0].Reason + ")");
            }

            if (!result.BakeInputPresent)
            {
                Console.Out.WriteLine("gap " + result.Package + ": no Meta t3d, so no bake input exists");
            }

            if (write)
            {
                L2WorldExportReport.Save(path, result, result.Terrain);
                Console.Out.WriteLine("wrote " + Path.GetRelativePath(repoRoot, path) + " ("
                    + result.Records.Count + " exports, " + result.InputGaps.Count + " input gaps, "
                    + (result.Succeeded ? "bake would succeed" : "bake would fail") + ")");
                continue;
            }

            string expected = L2WorldExportReport.Render(result, result.Terrain);
            string actual;
            try
            {
                actual = L2WorldExportReport.ReadAllText(path);
            }
            catch (FileNotFoundException ex)
            {
                Console.Error.WriteLine(ex.Message);
                mismatches++;
                continue;
            }

            if (!string.Equals(expected, actual, StringComparison.Ordinal))
            {
                mismatches++;
                Console.Error.WriteLine("world-export-report: " + Path.GetRelativePath(repoRoot, path)
                    + " is stale for " + result.Package + " (" + result.Records.Count
                    + " exports). Regenerate: dotnet run --project tools/world-export-report -- --write --tile "
                    + tileId);
            }
        }

        if (mismatches > 0)
            return ExitMismatch;

        Console.Out.WriteLine("world-export-report: " + tiles.Length + " tile report(s) match their dumps ("
            + tilesWithGaps + " with recorded input gaps, " + gapExports + " exports)");
        Console.Out.WriteLine("bake verdict: " + tilesSucceeded + "/" + tiles.Length + " tile(s) would succeed");
        for (int i = 0; i < failures.Count; i++)
            Console.Out.WriteLine("  would fail " + failures[i]);
        return 0;
    }

    static string ValueOf(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.Ordinal))
                return args[i + 1];
        }

        return null;
    }

    /// <summary>Walk up from the binary until <c>l2-unity/docs/interlude-ref</c> is found.</summary>
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "l2-unity", "docs", "interlude-ref")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            "repository root not found (no l2-unity/docs/interlude-ref above " + AppContext.BaseDirectory + ")");
    }
}
