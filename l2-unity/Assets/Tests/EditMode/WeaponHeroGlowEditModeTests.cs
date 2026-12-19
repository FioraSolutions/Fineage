using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2561 — weapongrp hero effect parsing from streaming Weapongrp_interlude.</summary>
public sealed class WeaponHeroGlowEditModeTests
{
    [Test]
    public void Streaming_weapongrp_all_is_hero_weapons_have_effA()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), path);

        var missing = new List<int>();
        foreach (string line in File.ReadLines(path))
        {
            if (line.StartsWith("tag\t"))
                continue;
            string[] cols = line.Split('\t');
            if (cols.Length <= WeaponHeroEffect.InterludeIsHero)
                continue;
            if (cols[WeaponHeroEffect.InterludeIsHero] != "1")
                continue;
            if (!int.TryParse(cols[1], out int id))
                continue;
            if (!WeaponHeroEffect.TryParseInterludeRow(cols, out _, out var right, out _) || !right.Present)
                missing.Add(id);
        }

        Assert.IsEmpty(missing, "is_hero rows missing effA: " + string.Join(", ", missing));
    }

    [Test]
    public void Infinity_bow_row_parses_from_streaming_file()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        string[] cols = null;
        foreach (string line in File.ReadLines(path))
        {
            string[] parts = line.Split('\t');
            if (parts.Length > 1 && parts[1] == "6619")
            {
                cols = parts;
                break;
            }
        }

        Assert.IsNotNull(cols);
        Assert.True(WeaponHeroEffect.TryParseInterludeRow(cols, out bool hero, out var right, out _));
        Assert.True(hero);
        Assert.AreEqual("LineageEffect.e_u092_i", right.LineageEffectName);
        Assert.AreEqual(
            "Data/Effects/e_u092_i/e_u092_i",
            WeaponHeroEffect.ResourcesPrefabPath(right.LineageEffectName));
    }
}