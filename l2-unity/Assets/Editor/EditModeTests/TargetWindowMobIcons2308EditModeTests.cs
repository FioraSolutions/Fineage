using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2308 Target window: mob attribute (NpcInfo) icons ~20% too big + extra icons.
/// Sources:
/// - Interlude TargetStatusWnd.uc UpdateNpcInfoTree: icon 15x15 (lines 543-544), column pitch 18 with 8 per row
///   (line 512), new row offset 3 (line 519); NpcInfo only for NPCs while expanded (lines 277-291).
/// - interface.xdat TargetStatusWnd.NpcInfo TreeCtrl x=18 y=40 158x33 (docs/ui-original/TargetStatusWnd.json).
/// - Interlude npcgrp.dat property_list (docs/interlude-ref/dats/npcgrp.tsv) via UIDATA_NPC.GetNpcProperty
///   (TargetStatusWnd.uc:282-283). Npcgrp_Classic.txt carries later-chronicle extras / level changes.
/// </summary>
public sealed class TargetWindowMobIcons2308EditModeTests
{
    const string MetaDir = "Data/Meta";

    static string ReadAsset(string relative)
    {
        string path = Path.Combine(Application.dataPath, relative);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        return File.ReadAllText(path);
    }

    static string Rule(string uss, string selector)
    {
        int start = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS rule " + selector);
        int end = uss.IndexOf('}', start);
        return uss.Substring(start, end - start);
    }

    static Dictionary<int, string> ReadInterludePropertyTable()
    {
        string path = Path.Combine(Application.streamingAssetsPath, MetaDir + "/NpcgrpPropertyList_Interlude.txt");
        Assert.IsTrue(File.Exists(path), "missing " + path);
        var map = new Dictionary<int, string>();
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;
            string[] cols = line.Split('\t');
            map[int.Parse(cols[0], CultureInfo.InvariantCulture)] = cols.Length > 1 ? cols[1] : "";
        }
        return map;
    }

    static Dictionary<int, string> ReadClassicPropertyLists()
    {
        string path = Path.Combine(Application.streamingAssetsPath, MetaDir + "/Npcgrp_Classic.txt");
        var map = new Dictionary<int, string>();
        foreach (string line in File.ReadAllLines(path))
        {
            Match id = Regex.Match(line, @"npc_id=(\d+)");
            if (!id.Success)
                continue;
            Match p = Regex.Match(line, @"property_list=\{([^}]*)\}");
            map[int.Parse(id.Groups[1].Value, CultureInfo.InvariantCulture)] = p.Success ? p.Groups[1].Value : "";
        }
        return map;
    }

    [Test]
    public void NpcInfoIconsUseInterlude15pxCellOn18pxPitch()
    {
        string uss = ReadAsset("Resources/Data/UI/_Elements/L2StyleSheet.uss");

        string shared = Rule(uss, ".l2-abnormal-icon,\n.target-window .target-effect-icon");
        StringAssert.Contains("width: 24px", shared, "abnormal strip keeps the 24px BuffWnd cell");

        string icon = Rule(uss, ".target-window .target-property-icon");
        foreach (string prop in new[] { "width", "height", "min-width", "min-height", "max-width", "max-height" })
            StringAssert.Contains(prop + ": 15px", icon, "TargetStatusWnd.uc:543-544 u_nTextureWidth/Height = 15");
        StringAssert.Contains("margin-right: 3px", icon, "18 px pitch - 15 px icon (TargetStatusWnd.uc:512)");
        StringAssert.Contains("margin-bottom: 3px", icon, "row gap 3 (TargetStatusWnd.uc:519)");
        StringAssert.DoesNotContain("24px", icon);

        string row = Rule(uss, ".target-window .target-properties-row");
        StringAssert.Contains("width: 158px", row, "xdat NpcInfo width 158");
        StringAssert.Contains("height: 33px", row, "xdat NpcInfo height 33");
        StringAssert.Contains("top: 40px", Rule(uss, ".il-native-target-expanded-body"), "xdat NpcInfo y=40 via expanded body");
        StringAssert.Contains("left: 6px", Rule(uss, ".il-native-target-expanded-body"), "xdat NpcInfo x=18 (12+6)");

        // 8 icons per row: 8 * 18 - 3 trailing gap = 141 <= 158.
        Assert.LessOrEqual(8 * 18 - 3, 158);
    }

    [Test]
    public void InterludePropertyTableMatchesInterludeNpcgrp()
    {
        Dictionary<int, string> table = ReadInterludePropertyTable();
        Assert.Greater(table.Count, 6000);

        // Festering Bat: race 4416 level 3 (Beasts) in Interlude.
        Assert.AreEqual("4416;3;4410;12;4411;12;4412;10;4413;10;4281;1;4276;1", table[20433]);
        // Gray Wolf: only the race icon in Interlude (Classic adds 47269/47270).
        Assert.AreEqual("4416;4", table[20525]);

        // Cross-check every row against the decrypted Interlude npcgrp reference in the repo docs.
        string refPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/interlude-ref/dats/npcgrp.tsv"));
        if (!File.Exists(refPath))
            Assert.Ignore("interlude-ref npcgrp.tsv not present");
        string[] lines = File.ReadAllLines(refPath);
        int checkedRows = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            string[] cols = lines[i].Split('\t');
            if (cols.Length < 9 || !int.TryParse(cols[0], out int npcId))
                continue;
            string list = cols[8].Trim().Trim('[', ']');
            string expected = list == "0" || list.Length == 0 ? "" : list.Replace(",", ";");
            Assert.IsTrue(table.ContainsKey(npcId), "npc " + npcId + " missing from Interlude property table");
            Assert.AreEqual(expected, table[npcId], "npc " + npcId + " property_list differs from Interlude npcgrp.dat");
            checkedRows++;
        }
        Assert.Greater(checkedRows, 6000);
    }

    [Test]
    public void ClassicNpcgrpDiffersFromInterludeForPlaytestMob()
    {
        Dictionary<int, string> classic = ReadClassicPropertyLists();
        // Documents the bug source: Classic export has race level 4 and two later-chronicle passives.
        Assert.AreEqual("4416;4;4410;12;4411;12;4412;10;4413;10;4281;1;4276;1;47291;1;47292;1", classic[20433]);
    }

    [Test]
    public void NpcgrpTableAppliesInterludePropertyListsAndTargetWindowHasNoClassicRemap()
    {
        string core = ReadAsset("Scripts/Database/NpcgrpTable.Lookup.Core.cs");
        StringAssert.Contains("ApplyInterludePropertyLists();", core);

        string helpers = ReadAsset("Scripts/Database/NpcgrpTable.Lookup.Helpers.cs");
        StringAssert.Contains("Data/Meta/NpcgrpPropertyList_Interlude.txt", helpers);
        StringAssert.Contains("InterludeDataMissingException", helpers, "missing Interlude table must fail loudly");

        string props = ReadAsset("Scripts/UI/Game/TargetWindow.Properties.Helpers.cs");
        StringAssert.DoesNotContain("ClassicPropertySkillRemap", props);
    }

    [Test]
    public void LoadedNpcgrpUsesInterludePropertyList()
    {
        var table = new NpcgrpTable();
        table.Initialize();
        Npcgrp bat = table.GetNpcgrp(20433);
        Assert.IsNotNull(bat, "Festering Bat 20433 missing from npcgrp");
        CollectionAssert.AreEqual(new[] { 4416, 4410, 4411, 4412, 4413, 4281, 4276 }, bat.PropertySkillIds);
        CollectionAssert.AreEqual(new[] { 3, 12, 12, 10, 10, 1, 1 }, bat.PropertySkillLevels);
    }
}
