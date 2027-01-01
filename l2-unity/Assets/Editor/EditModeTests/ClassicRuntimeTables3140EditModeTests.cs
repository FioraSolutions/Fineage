using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #3140: no legacy *Classic*.txt under client meta paths; consolidated audit lives in
/// scripts/check_classic_runtime_tables_3140.py and docs/interlude-ref/dats/classic-runtime-audit-3140.md.
/// </summary>
public sealed class ClassicRuntimeTables3140EditModeTests
{
    static readonly string[] LegacyClassicMetaFiles =
    {
        "SysString_Classic-eu.txt",
        "SystemMsg_Classic-eu.txt",
        "NpcName_Classic-eu.txt",
        "SkillName_Classic-eu.txt",
        "Skillgrp_Classic.txt",
        "Npcgrp_Classic.txt",
        "ActionName_Classic-eu.txt",
    };

    [Test]
    public void StreamingAssets_Meta_has_no_legacy_Classic_tables()
    {
        string metaDir = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        foreach (string name in LegacyClassicMetaFiles)
        {
            Assert.IsFalse(File.Exists(Path.Combine(metaDir, name)), "legacy Classic table present: " + name);
        }
    }

    [Test]
    public void StreamingAssets_and_Resources_Data_have_no_stray_Classic_txt()
    {
        string assetsRoot = Path.Combine(Application.dataPath, "..");
        string[] scanRoots =
        {
            Path.Combine(Application.streamingAssetsPath, "Data/Meta"),
            Path.GetFullPath(Path.Combine(assetsRoot, "Resources/Data")),
        };

        foreach (string root in scanRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            string[] hits = Directory
                .EnumerateFiles(root, "*Classic*.txt", SearchOption.AllDirectories)
                .ToArray();

            Assert.IsEmpty(
                hits,
                "unexpected *Classic*.txt under " + root + ": " + string.Join(", ", hits));
        }
    }
}