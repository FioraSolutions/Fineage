using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Lobby tables that must ship under <c>StreamingAssets</c> with exact on-disk casing (#FIN-1010).
/// </summary>
public sealed class StreamingAssetsStandaloneTablesEditModeTests
{
    [Test]
    public void LogongrpTable_ships_under_StreamingAssets_and_loads_rows()
    {
        string path = Path.Combine(Application.streamingAssetsPath, LogongrpTable.RelativePath);
        Assert.That(File.Exists(path), Is.True, "packaged logongrp table missing at " + path);
        Assert.That(path, Does.Contain("logongrp.txt"));
        Assert.That(path, Does.Not.Contain("Logongrp"));

        var table = new LogongrpTable();
        table.Initialize();
        Assert.That(table.LogonGrps, Is.Not.Null);
        Assert.That(table.LogonGrps.Count, Is.GreaterThan(0), "logongrp.txt parsed empty on " + path);
    }

    [Test]
    public void L2_skies_json_ships_under_StreamingAssets_and_LoadProps_succeeds()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2SkyBackdropMaterial.SkiesJsonRelativePath);
        Assert.That(File.Exists(path), Is.True, "packaged l2_skies.json missing at " + path);
        Assert.That(path, Does.Not.Contain("docs"), "sky env dump must not depend on repo docs/ in player builds");

        Dictionary<string, string> props = L2SkyBackdropMaterial.LoadProps();
        Assert.That(props, Is.Not.Null);
        Assert.That(props.Count, Is.GreaterThan(0), "l2_skies material props failed to load");
    }
}