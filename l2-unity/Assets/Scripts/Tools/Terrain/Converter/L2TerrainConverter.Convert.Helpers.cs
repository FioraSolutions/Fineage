#if (UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    private static GameObject GenerateMesh(Terrain map, Material terrainMat, bool generateHeightmap, bool applyHoles) {
        // Generate mesh
        GameObject destObject = new GameObject(terrainToConvert.gameObject.name);
        try {
            return GenerateMeshCore(map, terrainMat, generateHeightmap, applyHoles, destObject);
        } catch {
            if (destObject != null)
                UnityEngine.Object.DestroyImmediate(destObject);
            throw;
        }
    }

    private static GameObject GenerateMeshCore(Terrain map, Material terrainMat, bool generateHeightmap, bool applyHoles, GameObject destObject) {
        Vector3 initialPosition = map.transform.position;
        map.transform.position = Vector3.zero;
        TerrainRetailVertexGrid retail = TerrainRetailVertexGrid.FromHeightmap(grid);
        terrainToMesh.grid = grid;
        terrainToMesh.retailGrid = retail;
        terrainToMesh.useRetailVertexGrid = true;
        terrainToMesh.quadVisibilityBitmap = applyHoles && currentTerrainInfo != null
            ? currentTerrainInfo.quadVisibilityBitmap
            : null;
        terrainToMesh.applyQuadVisibilityHoles = applyHoles && terrainToMesh.quadVisibilityBitmap != null;
        terrainToMesh.terrain = terrainToConvert;
        terrainToMesh.dest = destObject;
        terrainToMesh.BuildMeshBase();
        if (generateHeightmap)
        {
            terrainToMesh.retailLocalHeights = TerrainRetailSheetHeightBuilder.BuildLocalHeights(
                mapToConvert,
                currentTerrainInfo,
                retail,
                out TerrainRetailSheetHeightBuilder.BuildReport buildReport);
            foreach (string line in buildReport.RepeatedBorders)
                Debug.LogWarning("[TerrainRetail] " + line);
            terrainToMesh.ApplyRetailHeights();
            // Retail QV holes drop triangles only; Mesh.Optimize() can weld vertices away.
        }
        map.transform.position = initialPosition;

        // World corner from TerrainInfo metadata — not the transient Unity Terrain transform,
        // which may carry the normalized editor offset (-128 UU) on rebaked tiles.
        if (currentTerrainInfo != null)
        {
            L2Ue2Terrain.ValidateTerrainScale(currentTerrainInfo.terrainScale, mapToConvert);
            destObject.transform.position = L2Ue2Terrain.UnityCorner(
                currentTerrainInfo.location,
                grid.SheetSizeUu(currentTerrainInfo.terrainScale));
        }
        else
        {
            destObject.transform.position = initialPosition;
        }
        destObject.isStatic = true;
        // The bake owns the layer: a tile that lands on Default is invisible to every layer-based ground query.
        L2TerrainLayerContract.Apply(destObject, mapToConvert);


        // Apply material to terrain (shared slot only; .material creates a non-asset instance that
        // PrefabUtility.SaveAsPrefabAsset serializes as {fileID: 0}).
        if (terrainMat != null) {
            MeshRenderer renderer = destObject.GetComponent<MeshRenderer>();
            if (renderer == null)
                throw new InvalidOperationException(
                    "[Interlude terrain] " + mapToConvert + ": terrain mesh has no MeshRenderer");
            renderer.sharedMaterial = terrainMat;
        }

        return destObject;
    }
}
#endif
