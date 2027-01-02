#if UNITY_EDITOR
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2813 PR1: fail-fast when tile t3d names StaticMeshes not present under Assets/Resources/Data/StaticMeshes.</summary>
[TestFixture]
public class TileStaticMeshAssetPreflightEditModeTests
{
    const string FixtureT3dAsset = "Assets/Editor/EditModeTests/Fixtures/prewrite_guard_missing_unity_mesh.txt";
    const string TempTile = "_test_staticmesh_asset_preflight_tmp";

    [Test]
    public void UnityStaticMeshAssetExists_accepts_shipped_interlude_fbx()
    {
        Assume.That(
            L2TileStaticMeshAssetPreflight.UnityStaticMeshAssetExists("field_deco_S.Dwarf_Grass.Dwarf_grass002"),
            "fixture mesh should exist in repo StaticMeshes tree");
    }

    [Test]
    public void TryValidateUnityAssets_fails_fixture_with_missing_mesh_and_logs_each_actor()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fixturePath = Path.Combine(projectRoot, FixtureT3dAsset);
        Assume.That(File.Exists(fixturePath), "missing fixture " + FixtureT3dAsset);

        string metaDir = Path.Combine(projectRoot, L2InterludeMapPaths.MetaFolder(TempTile));
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(TempTile);
        string tileDir = Path.Combine(projectRoot, L2InterludeMapPaths.TileAssetFolder(TempTile));

        try
        {
            Directory.CreateDirectory(metaDir);
            File.Copy(fixturePath, t3dPath, overwrite: true);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                @"\[StaticMesh\] tile " + TempTile + @" actor .* missing Unity asset for fineage_test_missing_s\.Preflight\.no_such_static_mesh_for_preflight.*"));

            Assert.IsFalse(L2TileStaticMeshAssetPreflight.TryValidateUnityAssets(TempTile, out string error));
            StringAssert.Contains("missing Unity assets", error);
        }
        finally
        {
            if (Directory.Exists(tileDir))
                Directory.Delete(tileDir, true);
            string tileMeta = tileDir + ".meta";
            if (File.Exists(tileMeta))
                File.Delete(tileMeta);
        }
    }

    [Test]
    public void Bake_pipeline_preflight_fails_GenerateStaticMeshScene_when_unity_mesh_missing()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fixturePath = Path.Combine(projectRoot, FixtureT3dAsset);
        Assume.That(File.Exists(fixturePath), "missing fixture " + FixtureT3dAsset);

        string metaDir = Path.Combine(projectRoot, L2InterludeMapPaths.MetaFolder(TempTile));
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(TempTile);
        string tileDir = Path.Combine(projectRoot, L2InterludeMapPaths.TileAssetFolder(TempTile));

        try
        {
            Directory.CreateDirectory(metaDir);
            File.Copy(fixturePath, t3dPath, overwrite: true);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                @"\[StaticMesh\] tile " + TempTile + @" actor .* missing Unity asset"));

            Assert.IsFalse(L2InterludeTileBakePipeline.TryPreflight(
                TempTile,
                L2InterludeBakeStep.GenerateStaticMeshScene,
                out string error));
            StringAssert.Contains("missing Unity assets", error);
        }
        finally
        {
            if (Directory.Exists(tileDir))
                Directory.Delete(tileDir, true);
            string tileMeta = tileDir + ".meta";
            if (File.Exists(tileMeta))
                File.Delete(tileMeta);
        }
    }

    [Test]
    public void GenerateStaticMeshesForMap_refuses_tile_with_missing_unity_mesh_before_scene_write()
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string fixturePath = Path.Combine(projectRoot, FixtureT3dAsset);
        Assume.That(File.Exists(fixturePath), "missing fixture " + FixtureT3dAsset);

        string metaDir = Path.Combine(projectRoot, L2InterludeMapPaths.MetaFolder(TempTile));
        string t3dPath = L2InterludeMapPaths.T3dAbsolutePath(TempTile);
        string tileDir = Path.Combine(projectRoot, L2InterludeMapPaths.TileAssetFolder(TempTile));

        try
        {
            Directory.CreateDirectory(metaDir);
            File.Copy(fixturePath, t3dPath, overwrite: true);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                @"\[StaticMesh\] tile " + TempTile + @" actor .* missing Unity asset"));

            var ex = Assert.Throws<System.InvalidOperationException>(() =>
                L2TerrainGeneratorTool.GenerateStaticMeshesForMap(
                    TempTile,
                    L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees));
            StringAssert.Contains("missing Unity assets", ex.Message);
        }
        finally
        {
            if (Directory.Exists(tileDir))
                Directory.Delete(tileDir, true);
            string tileMeta = tileDir + ".meta";
            if (File.Exists(tileMeta))
                File.Delete(tileMeta);
        }
    }
}
#endif