using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2329: the Dark Elven Village Broadcasting Tower crystal (npc 31031, LineageNPC.broadcasting_tower,
/// mesh LineageNpcs.castle_aden_controltower_jewel_m00) rendered at the imported mesh size. The original
/// class defaultproperties set DrawScale=3.0 (lineagenpc.u/broadcasting_tower.uc:51).
/// </summary>
public sealed class BroadcastingTowerCrystalScaleEditModeTests
{
    const string CrystalPrefab = "Data/Animations/LineageNPCs/castle_aden_controltower_jewel_m00/castle_aden_controltower_jewel_m00";
    GameObject _go;

    [TearDown]
    public void TearDown()
    {
        if (_go != null)
            Object.DestroyImmediate(_go);
        _go = null;
    }

    static Npcgrp RuntimeNpcgrp(int npcId)
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Npcgrp_Classic.txt");
        string key = "npc_id=" + npcId + "\t";
        foreach (string line in File.ReadAllLines(path))
        {
            if (!line.Contains(key))
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            foreach (string field in line.Split('\t'))
            {
                if (field.StartsWith("class_name="))
                    grp.ClassName = DatUtils.CleanupString(field.Substring("class_name=".Length));
                else if (field.StartsWith("mesh_name="))
                    grp.Mesh = DatUtils.CleanupString(field.Substring("mesh_name=".Length));
                else if (field.StartsWith("collision_height="))
                    grp.CollisionHeight = float.Parse(field.Substring("collision_height=".Length),
                        System.Globalization.CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter;
            }
            return grp;
        }
        throw new FileNotFoundException("npcgrp row " + npcId + " not found in " + path);
    }

    GameObject InstantiateCrystal()
    {
        GameObject prefab = Resources.Load<GameObject>(CrystalPrefab);
        Assert.IsNotNull(prefab, "crystal prefab missing at Resources/" + CrystalPrefab);
        _go = Object.Instantiate(prefab);
        return _go;
    }

    [Test]
    public void BroadcastingTower_31031_spawns_at_original_class_DrawScale_3()
    {
        Npcgrp grp = RuntimeNpcgrp(31031);
        Assert.AreEqual("LineageNPC.broadcasting_tower", grp.ClassName);
        Assert.AreEqual("LineageNpcs.castle_aden_controltower_jewel_m00", grp.Mesh);

        GameObject go = InstantiateCrystal();
        Assert.AreEqual(Vector3.one, go.transform.localScale, "imported crystal prefab root is authored at scale 1");

        // Same order as NpcSpawner.Spawn.
        EntitySpawnShared.ApplyNpcCollisionVisualScale(go, grp);
        EntitySpawnShared.ApplyNpcClassDrawScale(go, grp);

        Assert.AreEqual(new Vector3(3f, 3f, 3f), go.transform.localScale);
    }

    [Test]
    public void Pooled_instance_does_not_keep_or_accumulate_a_previous_DrawScale()
    {
        GameObject go = InstantiateCrystal();

        EntitySpawnShared.ApplyNpcClassDrawScale(go, RuntimeNpcgrp(31031));
        EntitySpawnShared.ApplyNpcClassDrawScale(go, RuntimeNpcgrp(31031));
        Assert.AreEqual(3f, go.transform.localScale.x, 1e-4f, "re-applying must not multiply");

        // Same pooled object reused for a pawn whose class keeps the Actor default DrawScale=1.
        Npcgrp plain = RuntimeNpcgrp(30001);
        Assert.AreEqual(1f, Ue2NpcDrawScale.Resolve(plain.NpcId, plain.ClassName));
        EntitySpawnShared.ApplyNpcClassDrawScale(go, plain);
        Assert.AreEqual(Vector3.one, go.transform.localScale);
    }

    [Test]
    public void DrawScale_table_covers_every_interlude_npc_and_cites_the_original()
    {
        string table = Path.Combine(Application.streamingAssetsPath, Ue2NpcDrawScale.RelativePath);
        Assert.IsTrue(File.Exists(table), table);
        bool cited = false;
        foreach (string line in File.ReadAllLines(table))
        {
            if (line.StartsWith("31031\t"))
            {
                Assert.AreEqual("31031\tLineageNPC.broadcasting_tower\t3\tlineagenpc.u/broadcasting_tower.uc:51", line.TrimEnd('\r'));
                cited = true;
            }
        }
        Assert.IsTrue(cited, "31031 row missing");

        string il = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/interlude-ref/dats/npcgrp.tsv"));
        Assert.IsTrue(File.Exists(il), il);
        int rows = 0;
        foreach (string line in File.ReadAllLines(il).Skip(1))
        {
            string[] cols = line.Split('\t');
            if (cols.Length < 2 || !int.TryParse(cols[0], out int id))
                continue;
            Assert.Greater(Ue2NpcDrawScale.Resolve(id, cols[1]), 0f);
            rows++;
        }
        Assert.Greater(rows, 6000);
    }

    [Test]
    public void Missing_npc_id_throws_with_npc_id_and_table_path()
    {
        var ex = Assert.Throws<System.InvalidOperationException>(() =>
            Ue2NpcDrawScale.Resolve(999999, "LineageNPC.no_such_class_2329"));
        StringAssert.Contains("999999", ex.Message);
        StringAssert.Contains(Ue2NpcDrawScale.RelativePath, ex.Message);
    }
}
