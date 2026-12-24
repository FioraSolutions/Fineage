#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[Flags]
public enum L2InterludeBakeStep
{
    None = 0,
    ImportBrushTextures = 1 << 0,
    ImportStaticMeshes = 1 << 1,
    GenerateMaterials = 1 << 2,
    GenerateStaticMeshScene = 1 << 3,
    GenerateTerrain = 1 << 4,
    BuildBrushes = 1 << 5,
    BuildSkyBackdrop = 1 << 11,
    ImportAmbientSounds = 1 << 6,
    BuildAmbientSounds = 1 << 7,
    ConvertTerrainToMesh = 1 << 8,
    GenerateDecoLayerMesh = 1 << 9,
    BuildCameras = 1 << 10,
    /// <summary>Shnok 0.1 material bind + water/translucent fix (per tile scope).</summary>
    BindStaticMeshMaterials = 1 << 12,
    /// <summary><see cref="L2InterludeStaticMeshColliders"/> on StaticMeshes.prefab.</summary>
    StaticMeshColliders = 1 << 13,
    /// <summary><see cref="L2InterludeWaterVolumes"/> child on StaticMeshes.prefab.</summary>
    WaterVolumes = 1 << 14,
    /// <summary>Verify streamable tile prefab via <see cref="L2InterludeTileSceneCli"/>.</summary>
    BuildTileScene = 1 << 15,

    PerTileUnityPipeline =
        ImportBrushTextures |
        ImportStaticMeshes |
        GenerateStaticMeshScene |
        GenerateTerrain |
        BuildBrushes |
        ImportAmbientSounds |
        BuildAmbientSounds |
        ConvertTerrainToMesh |
        GenerateDecoLayerMesh,

    AllPerTile = PerTileUnityPipeline | BuildCameras
}

public class L2InterludeTileBakeResult
{
    public string tileId;
    public bool success;
    public List<string> log = new List<string>();
}

public static partial class L2InterludeTileBakePipeline
{
    public static L2InterludeBakeStep DefaultSteps =>
        L2InterludeBakeStep.ImportBrushTextures |
        L2InterludeBakeStep.ImportStaticMeshes |
        L2InterludeBakeStep.GenerateStaticMeshScene |
        L2InterludeBakeStep.GenerateTerrain |
        L2InterludeBakeStep.BuildBrushes |
        L2InterludeBakeStep.ImportAmbientSounds |
        L2InterludeBakeStep.BuildAmbientSounds |
        L2InterludeBakeStep.ConvertTerrainToMesh |
        L2InterludeBakeStep.GenerateDecoLayerMesh;

    /// <summary>
    /// Unified tile bake CLI default: <see cref="DefaultSteps"/> plus post-bind, colliders, water, and tile prefab verify.
    /// Does not include global <see cref="GenerateMaterials"/>, optional sky, or cameras.
    /// </summary>
    public static L2InterludeBakeStep FullPerTileCliSteps =>
        DefaultSteps |
        L2InterludeBakeStep.BindStaticMeshMaterials |
        L2InterludeBakeStep.StaticMeshColliders |
        L2InterludeBakeStep.WaterVolumes |
        L2InterludeBakeStep.BuildTileScene;

    /// <summary>Global Shnok/2 material rebuild (game-wide; not part of <see cref="FullPerTileCliSteps"/>).</summary>
    public static void RunGlobalGenerateMaterials()
    {
        L2MaterialBuilder.RunSetupMaterials();
    }
}
#endif
