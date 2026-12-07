#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dumps the armorgrp identity/race fields the client resolves today, so the Classic-base removal
/// can be proved to change nothing for Interlude rows. Not a test: it writes the "before" snapshot
/// that the EditMode parity test compares against.
/// </summary>
public static class ArmorgrpBaselineDump
{
    [MenuItem("L2/Database/Dump Armorgrp Baseline")]
    public static void DumpMenu() => Dump(System.Environment.GetEnvironmentVariable("L2_ARMORGRP_DUMP")
        ?? "Docs/npc-audit/armorgrp_baseline.tsv");

    public static void Dump(string path)
    {
        var table = new ArmorgrpTable();
        table.Initialize();
        var ids = new List<int>(table.ArmorGrps.Keys);
        if (ids.Count == 0)
        {
            Debug.LogError("[ArmorDump] no rows; ArmorgrpTable.Initialize produced nothing");
            return;
        }
        ids.Sort();
        var sb = new StringBuilder();
        sb.Append("id\tarmor_type\tbody_part\tgrade\tpdef\tmdef\tmp_bonus\ticon");
        for (int r = 0; r < ModelTable.RACE_COUNT; r++)
            sb.Append("\tmodel").Append(r).Append("\ttex").Append(r);
        sb.Append('\n');

        for (int i = 0; i < ids.Count; i++)
        {
            Armorgrp g = table.GetArmor(ids[i]);
            if (g == null)
                continue;
            sb.Append(ids[i].ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(((int)g.ArmorType).ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(((int)g.BodyPart).ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(((int)g.Grade).ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(g.PDef.ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(g.MDef.ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(g.MpBonus.ToString(CultureInfo.InvariantCulture))
              .Append('\t').Append(g.Icon ?? "");
            for (int r = 0; r < ModelTable.RACE_COUNT; r++)
            {
                string model = g.FirstModel != null && r < g.FirstModel.Length ? g.FirstModel[r] : null;
                string tex = g.FirstTexture != null && r < g.FirstTexture.Length ? g.FirstTexture[r] : null;
                sb.Append('\t').Append(model ?? "").Append('\t').Append(tex ?? "");
            }
            sb.Append('\n');
        }

        string full = Path.IsPathRooted(path)
            ? path
            : Path.Combine(Directory.GetCurrentDirectory(), "..", path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, sb.ToString());
        Debug.Log("[ArmorDump] wrote " + ids.Count + " rows to " + full);
    }
}
#endif
