using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// <see cref="ItemIconExceptionTable"/> must load from <c>StreamingAssets</c> so Windows/macOS
/// standalone builds do not depend on a git checkout's <c>docs/</c> tree.
/// </summary>
public sealed class ItemIconExceptionTableStandaloneEditModeTests
{
    [Test]
    public void Runtime_table_ships_under_StreamingAssets_and_loads()
    {
        string path = Path.Combine(Application.streamingAssetsPath, ItemIconExceptionTable.RelativePath);
        Assert.That(File.Exists(path), Is.True, "packaged exception table missing at " + path);
        Assert.That(path, Does.Not.Contain("docs"), "table must not live under repo docs/");
        Assert.That(ItemIconExceptionTable.Load(), Is.Not.Null);
    }

    [Test]
    public void Runtime_scripts_do_not_reference_repo_docs_paths()
    {
        string scripts = Path.Combine(Application.dataPath, "Scripts");
        var violations = StandaloneRuntimeRepoPathGuard.ScanScriptsRoot(scripts);
        Assert.That(violations, Is.Empty, string.Join("\n", violations));
    }
}