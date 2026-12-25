using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The sea at the Talking Island shore drew as one flat, static sheet because the
/// WaterVolume builder wrote brush texel coordinates (one UV unit per Unreal unit)
/// instead of dividing by the material's UE2 U/V size. The 256-texel ocean tile
/// then repeated every 2 cm, the GPU sampled its smallest mip, and the flipbook
/// and oscillators were invisible. These tests pin the shared projection
/// (<see cref="L2BrushTexCoords"/>) and check the committed water meshes against
/// the one builder path (<see cref="L2InterludeWaterVolumes.TryBuildTile"/>).
/// </summary>
public sealed class L2WaterVolumeUvEditModeTests
{
    const string MapsRoot = "Assets/Resources/Data/Maps";

    [Test]
    public void Brush_projection_divides_by_the_material_size_and_flips_v()
    {
        Vector2 uv = L2BrushTexCoords.Project(new Vector3(512f, 128f, 7f), Vector3.zero,
            new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), 256f, 256f);
        Assert.AreEqual(2f, uv.x, 1e-6f);
        Assert.AreEqual(-0.5f, uv.y, 1e-6f);

        Vector2 ue = L2BrushTexCoords.ProjectUe(new Vector3(-16384f, 16384f, 500f), new Vector3(-16384f, 16384f, 500f),
            new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), 256f, 256f);
        Assert.AreEqual(Vector2.zero, ue, "the poly base projects to the tile origin");

        Assert.Throws<System.ArgumentException>(() =>
            L2BrushTexCoords.ProjectUe(Vector3.one, Vector3.zero, Vector3.right, Vector3.up, 0f, 256f));
    }

    [Test]
    public void WaterShader01_projects_one_ocean_tile_per_256_unreal_units()
    {
        Assert.IsTrue(L2WaterMaterialCli.TryMaterialTexelSize("WaterShader01", out int u, out int v, out string error), error);
        Assert.AreEqual(256, u, "ocean011 USize");
        Assert.AreEqual(256, v, "ocean011 VSize");
    }

    [Test]
    public void Talking_island_sea_mesh_matches_the_builder()
    {
        AssertTileMatchesBuilder("17_25");
    }

    [Test]
    [Category("Slow")]
    public void Every_committed_water_mesh_matches_the_builder()
    {
        int tiles = 0;
        foreach (string dir in Directory.GetDirectories(MapsRoot))
        {
            string tile = Path.GetFileName(dir);
            if (!File.Exists(Path.Combine(dir, tile + "_Water.asset")))
                continue;
            AssertTileMatchesBuilder(tile);
            tiles++;
        }
        Assert.Greater(tiles, 0, "no committed water meshes under " + MapsRoot);
    }

    [Test]
    public void Committed_water_uvs_are_material_tiles_not_texels()
    {
        // A 32768 UU tile is 128 ocean tiles; texel UVs reach ~250000.
        foreach (string dir in Directory.GetDirectories(MapsRoot))
        {
            string tile = Path.GetFileName(dir);
            string path = MapsRoot + "/" + tile + "/" + tile + "_Water.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
                continue;
            var uvs = new List<Vector2>();
            mesh.GetUVs(0, uvs);
            for (int i = 0; i < uvs.Count; i++)
                Assert.Less(Mathf.Max(Mathf.Abs(uvs[i].x), Mathf.Abs(uvs[i].y)), 1024f,
                    path + " uv[" + i + "] = " + uvs[i] + " is a texel coordinate, not a material tile");
        }
    }

    [Test]
    public void Tile_with_clean_dump_and_zero_water_volumes_succeeds_as_none()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        var notes = new List<string>();
        bool ok = L2InterludeWaterVolumes.TryBuildTile("l2_lobby", verts, uvs, tris, notes, out Material mat, out int faces);
        Assert.IsTrue(ok, "Expected succeeded (none) for l2_lobby: " + string.Join("; ", notes));
        Assert.AreEqual(0, faces);
        Assert.IsNull(mat);
        Assert.AreEqual(0, verts.Count);
        Assert.IsTrue(notes.Exists(n => n.Contains("succeeded (none)")), string.Join("; ", notes));
    }

    [Test]
    public void Tile_with_missing_dump_stays_an_error()
    {
        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("official #1670 dump not found"));
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        var notes = new List<string>();
        bool ok = L2InterludeWaterVolumes.TryBuildTile("99_99_missing_dump", verts, uvs, tris, notes, out Material _, out int faces);
        Assert.IsFalse(ok);
        Assert.AreEqual(0, faces);
        Assert.IsTrue(notes.Exists(n => n.Contains("no dump")), string.Join("; ", notes));
    }

    static void AssertTileMatchesBuilder(string tile)
    {
        string path = MapsRoot + "/" + tile + "/" + tile + "_Water.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        Assert.IsNotNull(mesh, "water mesh missing " + path);

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        var notes = new List<string>();
        Assert.IsTrue(L2InterludeWaterVolumes.TryBuildTile(tile, verts, uvs, tris, notes, out Material _, out int faces),
            tile + ": builder failed: " + string.Join("; ", notes));
        Assert.Greater(faces, 0, tile + ": builder produced no WaterVolume top face");

        var committedVerts = new List<Vector3>();
        var committedUvs = new List<Vector2>();
        mesh.GetVertices(committedVerts);
        mesh.GetUVs(0, committedUvs);
        Assert.AreEqual(verts.Count, committedVerts.Count, path + " vertex count differs from the builder; rebake water (Shnok/0.4)");
        for (int i = 0; i < verts.Count; i++)
        {
            Assert.Less((verts[i] - committedVerts[i]).magnitude, 0.01f, path + " vertex " + i + " differs from the builder");
            Assert.Less((uvs[i] - committedUvs[i]).magnitude, 1e-3f,
                path + " uv " + i + " = " + committedUvs[i] + ", builder " + uvs[i] + "; rebake water (Shnok/0.4)");
        }
    }

    [Test]
    public void TryBuildTile_InvalidDumpJson_ReturnsFalseAndNeverSucceededNone()
    {
        const string tempTile = "99_98_corrupt_dump";
        string dumpDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "docs", "interlude-ref", "world", "maps");
        string dumpPath = Path.Combine(dumpDir, tempTile + ".unr.json");
        try
        {
            Directory.CreateDirectory(dumpDir);
            File.WriteAllText(dumpPath, "{ \"not_exports\": [] }");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("has no valid exports array"));

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var notes = new List<string>();
            bool ok = L2InterludeWaterVolumes.TryBuildTile(tempTile, verts, uvs, tris, notes, out Material _, out int faces);
            Assert.IsFalse(ok, "invalid dump must return false");
            Assert.AreEqual(0, faces);
            Assert.IsTrue(notes.Exists(n => n.Contains("invalid dump")), string.Join("; ", notes));
            Assert.IsFalse(notes.Exists(n => n.Contains("succeeded (none)")), string.Join("; ", notes));
        }
        finally
        {
            if (File.Exists(dumpPath))
                File.Delete(dumpPath);
        }
    }

    [Test]
    public void WaterVolumes_step_fails_on_invalid_dump_without_exports()
    {
        const string tempTile = "99_97_corrupt_dump_step";
        string dumpDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "docs", "interlude-ref", "world", "maps");
        string dumpPath = Path.Combine(dumpDir, tempTile + ".unr.json");
        try
        {
            Directory.CreateDirectory(dumpDir);
            File.WriteAllText(dumpPath, "{ \"not_exports\": [] }");
            Assert.IsNotNull(L2InterludeTileBakePipeline.RunWaterVolumesImpl, "RunWaterVolumesImpl hook must be registered");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("has no valid exports array"));

            (bool success, string log) = L2InterludeTileBakePipeline.RunWaterVolumesImpl(tempTile);
            Assert.IsFalse(success, "WaterVolumes step must fail on an invalid dump: " + log);
            StringAssert.Contains("invalid dump", log);
            StringAssert.DoesNotContain("succeeded (none)", log);
        }
        finally
        {
            if (File.Exists(dumpPath))
                File.Delete(dumpPath);
        }
    }

    [Test]
    public void WaterVolumes_step_fails_on_corrupt_dump_json()
    {
        const string tempTile = "99_96_broken_json_step";
        string dumpDir = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "docs", "interlude-ref", "world", "maps");
        string dumpPath = Path.Combine(dumpDir, tempTile + ".unr.json");
        try
        {
            Directory.CreateDirectory(dumpDir);
            File.WriteAllText(dumpPath, "{ this is not json");
            Assert.IsNotNull(L2InterludeTileBakePipeline.RunWaterVolumesImpl, "RunWaterVolumesImpl hook must be registered");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("failed to read official dump"));

            (bool success, string log) = L2InterludeTileBakePipeline.RunWaterVolumesImpl(tempTile);
            Assert.IsFalse(success, "WaterVolumes step must fail on a corrupt dump: " + log);
            StringAssert.Contains("dump parse error", log);
            StringAssert.DoesNotContain("succeeded (none)", log);
        }
        finally
        {
            if (File.Exists(dumpPath))
                File.Delete(dumpPath);
        }
    }

    [Test]
    public void WaterVolumes_step_succeeds_for_l2_lobby_clean_dump_with_zero_volumes()
    {
        Assert.IsNotNull(L2InterludeTileBakePipeline.RunWaterVolumesImpl, "RunWaterVolumesImpl hook must be registered");
        (bool success, string log) = L2InterludeTileBakePipeline.RunWaterVolumesImpl("l2_lobby");
        Assert.IsTrue(success, log);
        StringAssert.Contains("succeeded (none)", log);
    }
}
