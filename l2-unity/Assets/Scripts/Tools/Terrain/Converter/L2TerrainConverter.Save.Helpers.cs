#if (UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    private static Material SaveMaterial(string saveFolder, Material terrainMat) {
        // Save material
        string materialPath = Path.Combine(saveFolder, mapToConvert + "_Mat.mat");

        terrainMat.name = mapToConvert + "_Mat";
        // Save the material as an asset; bind the returned asset (same guid), not the ephemeral instance.
        Material persisted = L2BakedAssetWriter.WriteInPlace(terrainMat, materialPath);
        AssetDatabase.Refresh();
        if (persisted == null)
            throw new InvalidOperationException(
                "[Interlude terrain] " + mapToConvert + ": failed to persist terrain material at " + materialPath);
        ValidatePersistedTerrainMaterialArrays(persisted, materialPath);
        return persisted;
    }

    internal static void ValidatePersistedTerrainMaterialArrays(Material mat, string materialPath)
    {
        if (mat == null || mat.shader == null)
            throw new InvalidOperationException(
                "[Interlude terrain] " + mapToConvert + ": terrain material missing after bake at " + materialPath);

        var layers = mat.HasProperty("_Layers") ? mat.GetTexture("_Layers") as Texture2DArray : null;
        var splats = mat.HasProperty("_Splatmaps") ? mat.GetTexture("_Splatmaps") as Texture2DArray : null;
        bool hadAlphamap = File.Exists(Path.Combine(Path.GetDirectoryName(materialPath) ?? "", mapToConvert + "_Alphamap.asset"));
        if (hadAlphamap && (layers == null || splats == null))
        {
            throw new InvalidOperationException(
                "[Interlude terrain] " + mapToConvert + ": baked material at " + materialPath
                + " lost _Layers or _Splatmaps (got layers=" + (layers != null) + ", splats=" + (splats != null)
                + "). Rebake must bind committed Texture2DArray assets, not in-memory copies.");
        }
    }

    /// <summary>Retail mesh rebakes need xy vertex grid on the material without regenerating arrays.</summary>
    internal static void PatchRetailSplatGridOnCommittedMaterial(string saveFolder, L2TerrainInfo terrainInfo)
    {
        string materialPath = Path.Combine(saveFolder, mapToConvert + "_Mat.mat").Replace("\\", "/");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (mat == null)
            throw new InvalidOperationException(
                "[Interlude terrain] " + mapToConvert + ": missing committed material at " + materialPath);

        int maskW = 0;
        int maskH = 0;
        var splatArr = mat.GetTexture("_Splatmaps") as Texture2DArray;
        if (splatArr != null)
        {
            maskW = splatArr.width;
            maskH = splatArr.height;
        }
        if (maskW <= 0 || maskH <= 0)
        {
            maskW = grid.Width;
            maskH = grid.Height;
        }

        var retail = TerrainRetailVertexGrid.FromHeightmap(grid);
        mat.SetVector("_L2TerrainSplatGrid", new Vector4(retail.VertexWidth, retail.VertexHeight, maskW, maskH));
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        ValidatePersistedTerrainMaterialArrays(mat, materialPath);
    }

    private static void SaveTerrain(string saveFolder, GameObject destObject) {
        // Save terrain Prefab
        string prefabPath = Path.Combine(saveFolder, mapToConvert + ".prefab");
        // Every ground query in the client selects by layer, so the layer is part of the saved contract.
        L2TerrainLayerContract.Apply(destObject, mapToConvert);
        // Ground collider for client-side gravity (mobs/NPC snap); non-convex, uses persisted mesh.
        MeshFilter mf = destObject.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) {
            MeshCollider mc = destObject.GetComponent<MeshCollider>();
            if (mc == null) mc = destObject.AddComponent<MeshCollider>();
            mc.convex = false;
            mc.sharedMesh = mf.sharedMesh;
        }
        PrefabUtility.SaveAsPrefabAsset(destObject, prefabPath);
    }
}
#endif
