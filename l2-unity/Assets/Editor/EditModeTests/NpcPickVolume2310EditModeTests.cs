using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2310: Festering Bat (npc 20433, LineageMonster.vampire_bat) was hard to target because the imported
/// click_area was fitted to the bind-pose mesh / CharacterController, while the bat's wait animation lifts
/// the body ~0.4..0.57 m. Retail picks against the collision cylinder (npcgrp collision_radius 10,
/// collision_height 33.5 UU half-height), so the pick volume must be that cylinder for every NPC.
/// </summary>
public sealed class NpcPickVolume2310EditModeTests
{
    const string BatPrefab = "Assets/Resources/Data/Animations/LineageMonsters/vampire_bat_m00/vampire_bat_m00_npc.prefab";
    const string GremlinPrefab = "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";
    const string BatWaitClip = "Assets/Resources/Data/Animations/LineageMonsters/vampire_bat_m00/vampire_bat_m00.ao_Wait.anim";
    const string Npcgrp = "Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt";
    const int FesteringBatId = 20433;
    const int GremlinId = 20001;

    GameObject _instance;

    [TearDown]
    public void TearDown()
    {
        if (_instance != null)
            UnityEngine.Object.DestroyImmediate(_instance);
        _instance = null;
    }

    static Npcgrp LoadNpcgrpRow(int npcId)
    {
        foreach (string line in File.ReadAllLines(Npcgrp))
        {
            Match id = Regex.Match(line, @"npc_id=(\d+)");
            if (!id.Success || int.Parse(id.Groups[1].Value) != npcId)
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            Match cls = Regex.Match(line, @"class_name=\[([^\]]*)\]");
            grp.ClassName = cls.Success ? cls.Groups[1].Value : null;
            Match r = Regex.Match(line, @"collision_radius=([-\d.]+)");
            Match h = Regex.Match(line, @"collision_height=([-\d.]+)");
            grp.CollisionRadius = r.Success ? float.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter : 0f;
            grp.CollisionHeight = h.Success ? float.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter : 0f;
            return grp;
        }
        Assert.Fail("npcgrp row " + npcId + " not found");
        return null;
    }

    GameObject SpawnLikeRuntime(string prefabPath, Npcgrp grp)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        _instance = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        _instance.SetActive(true);
        Entity entity = _instance.GetComponentInChildren<Entity>(true);
        EntitySpawnShared.EnsureEntityClickArea(_instance);
        EntitySpawnShared.ApplyNpcPickVolume(_instance, entity, grp);
        Physics.SyncTransforms();
        return _instance;
    }

    static BoxCollider PickBox(GameObject go)
    {
        Transform area = go.transform.Find(EntitySpawnShared.ClickAreaName);
        Assert.IsNotNull(area, "click_area missing");
        Assert.AreEqual(LayerMask.NameToLayer("EntityClick"), area.gameObject.layer);
        BoxCollider box = null;
        foreach (Collider c in area.GetComponents<Collider>())
        {
            if (!c.enabled)
                continue;
            Assert.IsNull(box, "more than one enabled pick collider");
            box = c as BoxCollider;
            Assert.IsNotNull(box, "pick collider is not a box: " + c.GetType().Name);
        }
        Assert.IsNotNull(box, "no enabled pick collider");
        return box;
    }

    static bool PickHits(GameObject go, Vector3 worldPoint, Vector3 direction)
    {
        Ray ray = new Ray(worldPoint - direction * 20f, direction);
        RaycastHit[] hits = Physics.RaycastAll(ray, 40f, LayerMask.GetMask("EntityClick"), QueryTriggerInteraction.Collide);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider != null && hit.collider.transform.IsChildOf(go.transform))
                return true;
        }
        return false;
    }

    [Test]
    public void FesteringBat_pick_volume_is_the_retail_collision_cylinder()
    {
        Npcgrp grp = LoadNpcgrpRow(FesteringBatId);
        Assert.AreEqual("LineageMonster.vampire_bat", grp.ClassName);
        Assert.AreEqual(10f / L2WorldUnits.UuPerMeter, grp.CollisionRadius, 1e-4f);
        Assert.AreEqual(33.5f / L2WorldUnits.UuPerMeter, grp.CollisionHeight, 1e-4f);

        GameObject bat = SpawnLikeRuntime(BatPrefab, grp);
        Bounds b = PickBox(bat).bounds;

        float radius = 10f / L2WorldUnits.UuPerMeter;
        float halfHeight = 33.5f / L2WorldUnits.UuPerMeter;
        Assert.AreEqual(2f * radius, b.size.x, 1e-3f);
        Assert.AreEqual(2f * radius, b.size.z, 1e-3f);
        Assert.AreEqual(2f * halfHeight, b.size.y, 1e-3f);
        Assert.AreEqual(0f, b.min.y, 1e-3f, "cylinder stands on the pawn root");
        Assert.AreEqual(halfHeight, b.center.y, 1e-3f);
    }

    [Test]
    public void FesteringBat_body_in_wait_animation_is_clickable()
    {
        AnimationClip wait = AssetDatabase.LoadAssetAtPath<AnimationClip>(BatWaitClip);
        Assert.IsNotNull(wait, BatWaitClip);

        Npcgrp grp = LoadNpcgrpRow(FesteringBatId);
        GameObject bat = SpawnLikeRuntime(BatPrefab, grp);

        Transform bip = FindBone(bat.transform, "Bip01");
        Assert.IsNotNull(bip, "Bip01");

        // Sample the hover: the wait clip bobs the root bone between ~0.73 and ~0.88 m.
        int samples = 8;
        for (int i = 0; i <= samples; i++)
        {
            wait.SampleAnimation(bat, wait.length * i / samples);
            Physics.SyncTransforms();
            Vector3 body = bip.position;
            Assert.Greater(body.y, 0.6f, "bat wait pose should hover, sample " + i);
            Assert.IsTrue(PickHits(bat, body, Vector3.forward), "front click on bat body misses at sample " + i + " y=" + body.y);
            Assert.IsTrue(PickHits(bat, body, Vector3.right), "side click on bat body misses at sample " + i + " y=" + body.y);
        }
    }

    [Test]
    public void Gremlin_pick_volume_uses_its_npcgrp_cylinder_too()
    {
        Npcgrp grp = LoadNpcgrpRow(GremlinId);
        GameObject gremlin = SpawnLikeRuntime(GremlinPrefab, grp);
        Bounds b = PickBox(gremlin).bounds;
        Assert.AreEqual(2f * grp.CollisionHeight, b.size.y, 1e-3f);
        Assert.AreEqual(2f * grp.CollisionRadius, b.size.x, 1e-3f);
        Assert.IsTrue(PickHits(gremlin, new Vector3(0f, grp.CollisionHeight, 0f), Vector3.forward));
    }

    [Test]
    public void Npcgrp_row_without_collision_falls_back_to_interlude_class_default()
    {
        // npc 20138 Gargoyle: its Classic npcgrp row carries no collision fields; LineageMonster.gargoyle
        // defaultproperties are CollisionRadius=16, CollisionHeight=50.
        Npcgrp grp = LoadNpcgrpRow(20138);
        Assert.AreEqual(0f, grp.CollisionRadius);
        float radius;
        float halfHeight;
        EntitySpawnShared.ResolveNpcCollisionCylinder(20138, grp, out radius, out halfHeight);
        Assert.AreEqual(16f / L2WorldUnits.UuPerMeter, radius, 1e-4f);
        Assert.AreEqual(50f / L2WorldUnits.UuPerMeter, halfHeight, 1e-4f);
    }

    [Test]
    public void Missing_collision_data_throws_naming_the_npc_id()
    {
        var grp = new Npcgrp { NpcId = 27483, ClassName = "LineageNpcEV.fire_flower", CollisionRadius = 0f, CollisionHeight = 0f };
        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            float r;
            float h;
            EntitySpawnShared.ResolveNpcCollisionCylinder(27483, grp, out r, out h);
        });
        StringAssert.Contains("27483", ex.Message);
    }

    static Transform FindBone(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
                return t;
        }
        return null;
    }
}
