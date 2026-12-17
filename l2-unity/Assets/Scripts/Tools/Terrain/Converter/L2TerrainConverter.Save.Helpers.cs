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

        // Save the material as an asset; bind the returned asset (same guid), not the ephemeral instance.
        Material persisted = L2BakedAssetWriter.WriteInPlace(terrainMat, materialPath);
        AssetDatabase.Refresh();
        if (persisted == null)
            throw new InvalidOperationException(
                "[Interlude terrain] " + mapToConvert + ": failed to persist terrain material at " + materialPath);
        return persisted;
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
