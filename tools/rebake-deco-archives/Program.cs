using System.Globalization;
using System.Text;

L2DecoMapPng.RegisterCodec();

string repoRoot = ResolveRepoRoot(args);
string unityRoot = L2DecoMapReader.UnityProjectRootFromRepo(repoRoot);
string mapsRoot = Path.Combine(unityRoot, "Assets", "Resources", "Data", "Maps");
if (!Directory.Exists(mapsRoot))
{
    Console.Error.WriteLine("Maps folder missing: " + mapsRoot);
    return 1;
}

var tileFilter = new HashSet<string>(StringComparer.Ordinal);
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--repo")
    {
        i++;
        continue;
    }

    if (args[i].StartsWith('-'))
        continue;
    if (string.Equals(args[i], repoRoot, StringComparison.Ordinal)
        || string.Equals(args[i], unityRoot, StringComparison.Ordinal))
    {
        continue;
    }

    tileFilter.Add(args[i]);
}

int bakedTiles = 0;
int bakedLayers = 0;
var errors = new List<string>();
var report = new List<string>();

foreach (string tileDir in Directory.GetDirectories(mapsRoot))
{
    string tileId = Path.GetFileName(tileDir);
    if (tileFilter.Count > 0 && !tileFilter.Contains(tileId))
        continue;

    string info0 = L2DecoTerrainInfo0Reader.TerrainInfo0Path(unityRoot, tileId);
    if (!File.Exists(info0))
        continue;

    L2DecoArchiveBakeCore.BakeOutcome outcome = L2DecoArchiveBakeCore.WriteForMap(unityRoot, tileId);
    if (!outcome.Ok)
    {
        errors.Add(tileId + ":\n" + string.Join("\n", outcome.Errors));
        continue;
    }

    bakedTiles++;
    bakedLayers += outcome.LayerCount;
    report.Add(tileId + ": " + outcome.LayerCount + " layers, " + (outcome.Bytes?.Length ?? 0) + " bytes");
}

string reportPath = Path.Combine(repoRoot, "tools", "rebake-deco-archives", "last-rebake-report.txt");
var header = new[]
{
    "rebaked_tiles=" + bakedTiles,
    "layer_slots=" + bakedLayers,
};
Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
File.WriteAllLines(reportPath, header.Concat(report).Concat(errors.Select(e => "error: " + e)), Encoding.UTF8);

Console.WriteLine("Rebaked " + bakedTiles + " tile(s), " + bakedLayers + " layer slot(s).");
Console.WriteLine("Report: " + reportPath);

if (errors.Count > 0)
{
    Console.Error.WriteLine(errors.Count + " tile(s) failed.");
    return 1;
}

return 0;

static string ResolveRepoRoot(string[] args)
{
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--repo" && i + 1 < args.Length && Directory.Exists(args[i + 1]))
            return Path.GetFullPath(args[i + 1]);
    }

    for (int i = 0; i < args.Length; i++)
    {
        if (args[i].StartsWith('-'))
            continue;
        if (Directory.Exists(args[i]) && File.Exists(Path.Combine(args[i], "AGENTS.md")))
            return Path.GetFullPath(args[i]);
    }

    string dir = AppContext.BaseDirectory;
    while (!string.IsNullOrEmpty(dir))
    {
        if (File.Exists(Path.Combine(dir, "AGENTS.md")) && Directory.Exists(Path.Combine(dir, "l2-unity")))
            return dir;
        dir = Directory.GetParent(dir)?.FullName;
    }

    throw new InvalidOperationException("Fineage repo root not found; pass --repo <path>");
}