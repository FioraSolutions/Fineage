using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// #2502: solid-subset collider bake must decode only the Position attribute of the
/// interleaved vertex stream and honour SubMeshDescriptor.baseVertex.
/// </summary>
public sealed class L2StaticMeshColliderBakeEditModeTests
{
    const string SolidColliderRoot = "Assets/Resources/Data/Meta/StaticMeshSolidColliders";

    static Material MakeMaterial(string shaderName, string name)
    {
        Shader shader = Shader.Find(shaderName);
        Assert.IsNotNull(shader, "shader not found: " + shaderName);
        return new Material(shader) { name = name };
    }

    static Mesh MakeInterleavedMesh()
    {
        var verts = new Vector3[12];
        var normals = new Vector3[12];
        var tangents = new Vector4[12];
        var uvs = new Vector2[12];
        for (int i = 0; i < 12; i++)
        {
            verts[i] = new Vector3(100f + i * 7f, 200f + (i % 3) * 5f, -300f - (i % 4) * 3f);
            normals[i] = Vector3.up;
            tangents[i] = new Vector4(1f, 0f, 0f, 1f);
            uvs[i] = new Vector2(i * 0.1f, 1f - i * 0.05f);
        }
        var mesh = new Mesh { name = "interleaved_2502" };
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.uv = uvs;
        // index buffer: [solid 0..3][foliage 4..7][solid with baseVertex 8 -> local 0..3]
        int[] indices = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 0, 1, 2, 0, 2, 3 };
        mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt32);
        mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
        mesh.subMeshCount = 3;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, 6));
        mesh.SetSubMesh(1, new SubMeshDescriptor(6, 6));
        mesh.SetSubMesh(2, new SubMeshDescriptor(12, 6) { baseVertex = 8 });
        mesh.RecalculateBounds();
        return mesh;
    }

    [Test]
    public void Solid_subset_uses_positions_only_and_honours_base_vertex()
    {
        Mesh render = MakeInterleavedMesh();
        Assert.Greater(render.GetVertexBufferStride(0), 12, "test mesh must be interleaved");
        Material solid = MakeMaterial("Sprites/Default", "solid_2502");
        Material leaf = MakeMaterial(L2Ue2MaterialApply.TreeLeafShaderName, "leaf_2502");
        Assert.IsTrue(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(solid));
        Assert.IsFalse(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(leaf));

        var result = L2StaticMeshColliderBake.ResolveColliderMesh(render, new[] { solid, leaf, solid }, "test_2502");
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.SolidSubset, result.Kind);
        Mesh collider = result.Mesh;
        Assert.IsNotNull(collider);

        CollectionAssert.AreEqual(render.vertices, collider.vertices);
        int[] tris = collider.triangles;
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3, 8, 9, 10, 8, 10, 11 }, tris);
        Bounds rb = render.bounds;
        rb.Expand(0.001f);
        foreach (int t in tris)
            Assert.IsTrue(rb.Contains(collider.vertices[t]), "collider vertex outside render bounds: " + collider.vertices[t]);

        Object.DestroyImmediate(collider);
        Object.DestroyImmediate(render);
        Object.DestroyImmediate(solid);
        Object.DestroyImmediate(leaf);
    }

    [Test]
    public void Every_baked_solid_collider_matches_its_render_mesh_bounds()
    {
        string abs = Path.Combine(Path.GetDirectoryName(Application.dataPath), SolidColliderRoot);
        Assert.IsTrue(Directory.Exists(abs), abs);
        string[] files = Directory.GetFiles(abs, "*_solid.asset");
        Assert.Greater(files.Length, 0, "no baked solid colliders");
        int bad = 0;
        var report = new System.Text.StringBuilder();
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            string assetPath = SolidColliderRoot + "/" + name;
            Mesh collider = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            Assert.IsNotNull(collider, assetPath);
            string renderGuid = name.Substring(0, name.Length - "_solid.asset".Length);
            string renderPath = AssetDatabase.GUIDToAssetPath(renderGuid);
            Assert.IsFalse(string.IsNullOrEmpty(renderPath), "render mesh guid not found for " + assetPath);
            Mesh render = AssetDatabase.LoadAssetAtPath<Mesh>(renderPath);
            Assert.IsNotNull(render, "render mesh missing at " + renderPath + " for " + assetPath);

            Vector3[] cv = collider.vertices;
            string reason = null;
            if (cv.Length != render.vertexCount)
                reason = "vertexCount " + cv.Length + " != render " + render.vertexCount;
            else
            {
                Bounds rb = render.bounds;
                rb.Expand(Mathf.Max(0.01f, rb.size.magnitude * 1e-4f));
                foreach (Vector3 v in cv)
                {
                    if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)
                        || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z))
                    { reason = "non-finite vertex"; break; }
                    if (!rb.Contains(v)) { reason = "vertex " + v + " outside render bounds " + render.bounds; break; }
                }
            }
            if (reason != null)
            {
                bad++;
                if (bad <= 20)
                    report.AppendLine(assetPath + " (" + render.name + "): " + reason);
            }
        }
        Assert.AreEqual(0, bad, bad + "/" + files.Length + " broken solid colliders:\n" + report);
    }

    [Test]
    public void Orc_village_central_plaza_platform_has_walkable_collision_for_player_and_npcs()
    {
        const string prefabPath = "Assets/Resources/Data/Maps/18_14/StaticMeshes.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);

        GameObject instance = Object.Instantiate(prefab);
        try
        {
            Transform altar = null;
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Rion_Orc_Village_S.Orc_signalfire")
                {
                    altar = t;
                    break;
                }
            }
            Assert.IsNotNull(altar, "Rion_Orc_Village_S.Orc_signalfire not found in " + prefabPath);

            int staticMeshLayer = LayerMask.NameToLayer("StaticMesh");
            Assert.AreEqual(staticMeshLayer, altar.gameObject.layer, "Orc_signalfire must be on StaticMesh layer");

            MeshCollider mc = altar.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc, "Orc_signalfire missing MeshCollider");
            Assert.IsTrue(mc.enabled, "Orc_signalfire MeshCollider disabled");
            Assert.IsNotNull(mc.sharedMesh, "Orc_signalfire MeshCollider.sharedMesh is null");

            var flags = altar.GetComponent<L2InterludeStaticMeshActorCollision>();
            Assert.IsNotNull(flags, "Orc_signalfire missing L2InterludeStaticMeshActorCollision");
            Assert.IsTrue(flags.bCollideActors && flags.bBlockActors && flags.bBlockZeroExtentTraces,
                "Orc_signalfire must block actors and zero-extent traces");

            Physics.SyncTransforms();
            LayerMask walkable = WorldPlacement.CurrentWalkableMask;

            // L2 -> Unity: X = L2_Y / UuPerMeter, Y = L2_Z / UuPerMeter, Z = L2_X / UuPerMeter
            // Cast from 1.5m above the platform floor (below the overhead canopy at Y ~ +1.74m).
            var probes = new (string label, Vector3 origin, float minY, float maxY)[]
            {
                ("Newbie Guide (30602)", new Vector3(-113598f / L2WorldUnits.UuPerMeter, -2.5f, -45032f / L2WorldUnits.UuPerMeter), -4.5f, -4.0f),
                ("Adventure Guildsman (31784)", new Vector3(-113696f / L2WorldUnits.UuPerMeter, -2.5f, -44976f / L2WorldUnits.UuPerMeter), -4.5f, -4.0f),
                ("West steps", new Vector3(-113603f / L2WorldUnits.UuPerMeter, -2.5f, -45150f / L2WorldUnits.UuPerMeter), -5.0f, -4.3f),
            };

            foreach (var p in probes)
            {
                bool hitOk = Physics.Raycast(p.origin, Vector3.down, out RaycastHit hit, 5f, walkable, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(hitOk, "Walkable raycast missed Orc_signalfire at " + p.label + " origin=" + p.origin);
                Assert.AreSame(mc, hit.collider, "Expected hit on Orc_signalfire at " + p.label + ", got " + hit.collider.name);
                Assert.Greater(hit.normal.y, 0.7f, "Surface at " + p.label + " must face upward, normal=" + hit.normal);
                Assert.GreaterOrEqual(hit.point.y, p.minY, "Hit too low at " + p.label + ": y=" + hit.point.y);
                Assert.LessOrEqual(hit.point.y, p.maxY, "Hit too high at " + p.label + ": y=" + hit.point.y);
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Every_tile_static_mesh_collider_has_non_null_mesh()
    {
        string mapsAbs = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/Resources/Data/Maps");
        Assert.IsTrue(Directory.Exists(mapsAbs), mapsAbs);
        int checkedColliders = 0;
        int nullCount = 0;
        var report = new System.Text.StringBuilder();

        foreach (string tileDir in Directory.GetDirectories(mapsAbs))
        {
            string tile = Path.GetFileName(tileDir);
            string prefabPath = "Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab";
            if (!File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), prefabPath)))
                continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, prefabPath);

            foreach (MeshCollider mc in prefab.GetComponentsInChildren<MeshCollider>(true))
            {
                MeshFilter mf = mc.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;
                checkedColliders++;
                if (mc.sharedMesh == null)
                {
                    nullCount++;
                    if (nullCount <= 25)
                        report.AppendLine(prefabPath + " -> " + mc.gameObject.name);
                }
            }
        }

        Assert.Greater(checkedColliders, 0, "no StaticMesh MeshColliders found");
        Assert.AreEqual(0, nullCount, nullCount + " MeshCollider(s) have null sharedMesh:\n" + report);
    }

    [Test]
    public void Orc_village_weapon_armor_shop_entrance_has_walkable_collision()
    {
        const string prefabPath = "Assets/Resources/Data/Maps/18_14/StaticMeshes.prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);

        GameObject instance = Object.Instantiate(prefab);
        try
        {
            int staticMeshLayer = LayerMask.NameToLayer("StaticMesh");
            int shopCount = 0;
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Rion_Orc_Village_S.Orc_SH")
                    continue;
                shopCount++;
                Assert.AreEqual(staticMeshLayer, t.gameObject.layer, "Orc_SH must be on StaticMesh layer");
                MeshCollider mc = t.GetComponent<MeshCollider>();
                Assert.IsNotNull(mc, "Orc_SH missing MeshCollider");
                Assert.IsTrue(mc.enabled, "Orc_SH MeshCollider disabled");
                Assert.IsNotNull(mc.sharedMesh, "Orc_SH MeshCollider.sharedMesh is null");
            }
            Assert.GreaterOrEqual(shopCount, 1, "Rion_Orc_Village_S.Orc_SH not found in " + prefabPath);

            Physics.SyncTransforms();
            LayerMask walkable = WorldPlacement.CurrentWalkableMask;
            float invUu = 1f / L2WorldUnits.UuPerMeter;

            // Weapon & Armor Shop (Jakal 30558, Kunai 30559, and entrance threshold)
            var probes = new (string label, Vector3 origin, float minY, float maxY)[]
            {
                ("Trader Jakal (30558)", new Vector3(-111486f * invUu, -3.5f, -44416f * invUu), -5.0f, -4.5f),
                ("Trader Kunai (30559)", new Vector3(-111824f * invUu, -3.5f, -43905f * invUu), -5.0f, -4.5f),
                ("Shop entrance threshold", new Vector3(-112050f * invUu, -3.5f, -44350f * invUu), -5.1f, -4.6f),
            };

            foreach (var pr in probes)
            {
                bool hitOk = Physics.Raycast(pr.origin, Vector3.down, out RaycastHit hit, 3.0f, walkable, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(hitOk, "Walkable raycast missed Orc Village Weapon & Armor Shop at " + pr.label);
                Assert.Greater(hit.normal.y, 0.7f, "Surface at " + pr.label + " must face upward, normal=" + hit.normal);
                Assert.GreaterOrEqual(hit.point.y, pr.minY, "Hit too low at " + pr.label + ": y=" + hit.point.y);
                Assert.LessOrEqual(hit.point.y, pr.maxY, "Hit too high at " + pr.label + ": y=" + hit.point.y);
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Static_mesh_alpha_test_architectural_materials_stay_solid()
    {
        // Architectural/dungeon grates with UE2 AlphaTest + RoleStaticMesh must remain solid,
        // while RoleTreeLeaf crowns remain non-solid.
        Material ssqGrate = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/StaticMeshes/SSQ_dungeon_S/Materials/SSQ_netalpa01_m.mat");
        Assert.IsNotNull(ssqGrate, "SSQ_netalpa01_m.mat not found");
        Assert.IsTrue(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(ssqGrate),
            "Catacomb floor grate SSQ_netalpa01_m (RoleStaticMesh) must block solid collision");

        Material elfGuardMask = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/StaticMeshes/Field_Deco_Artifact_S/Materials/elfguard_alpa01mask.mat");
        Assert.IsNotNull(elfGuardMask, "elfguard_alpa01mask.mat not found");
        Assert.IsTrue(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(elfGuardMask),
            "elfguard_alpa01mask (RoleStaticMesh) must block solid collision");

        Material treeLeaf = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/StaticMeshes/Oren_tree_S/Materials/Oren_Darkelf_Leaf002_1.mat");
        Assert.IsNotNull(treeLeaf, "Oren_Darkelf_Leaf002_1.mat not found");
        Assert.IsFalse(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(treeLeaf),
            "Oren_Darkelf_Leaf002_1 (RoleTreeLeaf) must remain non-solid");

        Material flameFinal = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/Textures/FX_E_T/Materials/Default_Flame_Final.mat");
        Material flameGlow = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Resources/Data/Textures/FX_E_T/Materials/de_fire_glow_shader.mat");
        Assert.IsNotNull(flameFinal, "Default_Flame_Final.mat");
        Assert.IsNotNull(flameGlow, "de_fire_glow_shader.mat");
        Assert.IsFalse(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(flameFinal),
            "Default_Flame_Final (RoleFlameAdd) must not block solid collision");
        Assert.IsFalse(L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(flameGlow),
            "de_fire_glow_shader (RoleFlameGlow) must not block solid collision");
    }

    [Test]
    public void Catacomb_floor_grate_and_castle_gate_tower_have_walkable_colliders()
    {
        // 19_18 Catacomb: SSQ_BRoom02_Btmobj was previously stripped as FoliageOnly, causing -0.91m sinks.
        GameObject prefab1918 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Data/Maps/19_18/StaticMeshes.prefab");
        Assert.IsNotNull(prefab1918);
        GameObject inst1918 = Object.Instantiate(prefab1918);
        try
        {
            int gratesChecked = 0;
            MeshCollider firstGrate = null;
            foreach (Transform t in inst1918.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "SSQ_dungeon_S.Broken_SSQ.SSQ_BRoom02_Btmobj")
                    continue;
                MeshCollider mc = t.GetComponent<MeshCollider>();
                Assert.IsNotNull(mc, "SSQ_BRoom02_Btmobj missing MeshCollider");
                Assert.IsTrue(mc.enabled, "SSQ_BRoom02_Btmobj MeshCollider disabled");
                Assert.IsNotNull(mc.sharedMesh, "SSQ_BRoom02_Btmobj MeshCollider.sharedMesh is null");
                if (firstGrate == null) firstGrate = mc;
                gratesChecked++;
            }
            Assert.Greater(gratesChecked, 0, "No SSQ_BRoom02_Btmobj found in 19_18");

            Physics.SyncTransforms();
            Mesh gm = firstGrate.sharedMesh;
            Vector3[] gv = gm.vertices;
            int[] gt = gm.triangles;
            Vector3 probeWorld = firstGrate.bounds.center;
            bool foundUpTri = false;
            for (int i = 0; i + 2 < gt.Length; i += 3)
            {
                Vector3 a = firstGrate.transform.TransformPoint(gv[gt[i]]);
                Vector3 b = firstGrate.transform.TransformPoint(gv[gt[i + 1]]);
                Vector3 c = firstGrate.transform.TransformPoint(gv[gt[i + 2]]);
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude > 1e-6f && n.normalized.y > 0.8f)
                {
                    probeWorld = (a + b + c) / 3f;
                    foundUpTri = true;
                    break;
                }
            }
            Assert.IsTrue(foundUpTri, "SSQ_BRoom02_Btmobj has no upward-facing floor triangle");
            Vector3 origin = new Vector3(probeWorld.x, probeWorld.y + 0.5f, probeWorld.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, 1.5f,
                WorldPlacement.CurrentWalkableMask, QueryTriggerInteraction.Ignore);
            bool hitGrate = false;
            foreach (var h in hits)
            {
                if (h.collider == firstGrate && h.normal.y > 0.7f)
                {
                    hitGrate = true;
                    break;
                }
            }
            Assert.IsTrue(hitGrate, "Walkable raycast missed Catacomb floor grate SSQ_BRoom02_Btmobj at " + origin);
        }
        finally
        {
            Object.DestroyImmediate(inst1918);
        }

        // 20_22 Dion Castle: Main_Gate_Tower must keep its full solid render mesh (no stripped *_solid.asset).
        GameObject prefab2022 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Data/Maps/20_22/StaticMeshes.prefab");
        Assert.IsNotNull(prefab2022);
        const string gateMeshRef = "Castle_Kent_s.Main_Gate_Tower";
        int gateCount = 0;
        foreach (Transform t in prefab2022.GetComponentsInChildren<Transform>(true))
        {
            if (!string.Equals(L2StaticMeshActorRef.GetMeshRef(t.gameObject), gateMeshRef, System.StringComparison.Ordinal))
                continue;
            MeshFilter mf = t.GetComponent<MeshFilter>();
            MeshCollider mc = t.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc, "Main_Gate_Tower missing MeshCollider");
            Assert.AreSame(mf.sharedMesh, mc.sharedMesh, "Main_Gate_Tower should use full solid render mesh");
            gateCount++;
        }
        Assert.Greater(gateCount, 0, "No " + gateMeshRef + " found in 20_22");
    }

    [Test]
    public void Every_tile_static_mesh_with_solid_submesh_has_walkable_collider()
    {
        string mapsAbs = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Assets/Resources/Data/Maps");
        Assert.IsTrue(Directory.Exists(mapsAbs), mapsAbs);
        int checkedPlacements = 0;
        int missingSolid = 0;
        var report = new System.Text.StringBuilder();
        var solidByMaterial = new System.Collections.Generic.Dictionary<Material, bool>();
        int unwalkableLayer = LayerMask.NameToLayer("Unwalkable");

        bool prevIgnore = UnityEngine.TestTools.LogAssert.ignoreFailingMessages;
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        try
        {
            foreach (string tileDir in Directory.GetDirectories(mapsAbs))
            {
                string tile = Path.GetFileName(tileDir);
                string prefabPath = "Assets/Resources/Data/Maps/" + tile + "/StaticMeshes.prefab";
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), prefabPath)))
                    continue;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.IsNotNull(prefab, prefabPath);

                foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    if (L2WaterVolumeSurface.IsInWaterVolumeSubtree(mf.gameObject))
                        continue;
                    if (mf.gameObject.layer == unwalkableLayer
                        || mf.gameObject.name.StartsWith("speaking_tree_s.", System.StringComparison.Ordinal))
                        continue;
                    var flags = mf.GetComponent<L2InterludeStaticMeshActorCollision>();
                    if (flags == null || !flags.WantsMeshCollider)
                        continue;
                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr == null)
                        continue;
                    Material[] mats = mr.sharedMaterials;
                    if (mats == null || mats.Length != mf.sharedMesh.subMeshCount)
                        continue;
                    bool anyNull = false;
                    bool anySolid = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material mat = mats[i];
                        if (mat == null) { anyNull = true; break; }
                        if (anySolid)
                            continue;
                        if (!solidByMaterial.TryGetValue(mat, out bool blocks))
                        {
                            blocks = L2StaticMeshColliderBake.SubmeshBlocksSolidCollision(mat);
                            solidByMaterial[mat] = blocks;
                        }
                        if (blocks)
                            anySolid = true;
                    }
                    if (anyNull || !anySolid)
                        continue;

                    checkedPlacements++;
                    MeshCollider mc = mf.GetComponent<MeshCollider>();
                    if (mc == null || !mc.enabled || mc.sharedMesh == null)
                    {
                        missingSolid++;
                        if (missingSolid <= 25)
                            report.AppendLine(prefabPath + " -> " + mf.gameObject.name);
                    }
                }
            }
        }
        finally
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = prevIgnore;
        }

        Assert.Greater(checkedPlacements, 0, "no solid StaticMesh placements found");
        Assert.AreEqual(0, missingSolid, missingSolid + " solid StaticMesh placement(s) missing enabled MeshCollider:\n" + report);
    }
}
