using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>
/// The committed per-export reports are the reviewable proof of the bake inventory. CI must fail
/// when a dump or the classifier moved and a report was not regenerated:
/// <c>dotnet run --project tools/world-export-report -- --write</c>.
/// </summary>
public sealed class WorldExportReportFreshnessTests
{
    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "l2-unity", "docs", "interlude-ref", "world")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
    }

    public static IEnumerable<object[]> CommittedTiles()
    {
        string root = RepoRoot();
        string maps = Path.Combine(root, "l2-unity", "Assets", "Resources", "Data", "Maps");
        foreach (string dir in Directory.GetDirectories(maps).OrderBy(x => x, StringComparer.Ordinal))
        {
            string tileId = Path.GetFileName(dir);
            if (tileId != "Meta")
                yield return new object[] { tileId };
        }
    }

    [Theory]
    [MemberData(nameof(CommittedTiles))]
    public void Committed_report_has_one_data_row_per_dump_export(string tileId)
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(tileId, root);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);
        string path = L2WorldExportReport.ReportPath(root, package.Package);

        // Counted from the report text itself, ignoring the header and the '#' provenance,
        // bake-input and input-gap lines: a data row is one classified export.
        int dataRows = 0;
        foreach (string line in L2WorldExportReport.ReadAllText(path).Split('\n'))
        {
            if (line.Length == 0 || line[0] == '#')
                continue;
            string first = line.Split('\t')[0];
            if (first == L2WorldExportReport.Header[0])
                continue;
            dataRows++;
        }

        Assert.Equal(package.Exports.Count, dataRows);
    }

    [Theory]
    [MemberData(nameof(CommittedTiles))]
    public void Committed_report_matches_the_dump_and_the_classifier(string tileId)
    {
        string root = RepoRoot();
        L2WorldTilePackage tile = L2InterludeWorldTileCatalog.Resolve(tileId, root);
        L2InterludeWorldPackage package = L2InterludeWorldPackage.Load(tile.DumpPath);

        L2WorldBakeInputs inputs = L2WorldBakeInputs.ForTile(root, tileId);

        L2WorldBakeClassificationResult result = L2WorldExportClassifier.Classify(package, inputs);
        string path = L2WorldExportReport.ReportPath(root, result.Package);
        Assert.True(File.Exists(path),
            "missing report " + path + "; regenerate: dotnet run --project tools/world-export-report -- --write --tile " + tileId);
        string rendered = L2WorldExportReport.Render(result, result.Terrain);
        Assert.Equal(rendered, L2WorldExportReport.ReadAllText(path));

        // A committed report is checkout-independent: the reason names the repo-relative input.
        string rootNorm = root.Replace('\\', '/').TrimEnd('/');
        Assert.DoesNotContain(rootNorm, rendered.Replace('\\', '/'));
        foreach (L2WorldBakeInputGap gap in result.InputGaps)
            Assert.DoesNotContain(rootNorm, gap.Reason.Replace('\\', '/'));

        // The report is a full inventory, not a happy-path subset: every export is in it.
        L2WorldExportReportFile committed = L2WorldExportReport.Load(path);
        Assert.Equal(result.Records.Count, committed.Records.Count);
        Assert.Equal(
            package.Exports.Count,
            committed.Count(L2WorldExportResolution.Reconstructed)
            + committed.Count(L2WorldExportResolution.IntentionallyUnsupported)
            + committed.Count(L2WorldExportResolution.NotInMap)
            + committed.Count(L2WorldExportResolution.InvalidSource));
    }
}
