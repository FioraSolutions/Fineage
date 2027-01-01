#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Fineage.TerrainBsp;
using UnityEditor;
using UnityEngine;

public partial class L2BrushBuilder
{
    /// <summary>
    /// Build the original PF_FakeBackdrop shell as a separate L2Sky mesh.
    /// UE2's renderer consumes this before clearing depth; it is not a world
    /// brush and must not participate in CSG carving or collisions.
    /// </summary>
    public static GameObject BuildSkyFromT3d(string t3dAbsolutePath)
    {
        var brushes = L2T3DBrushParser.ParseFile(t3dAbsolutePath);
        Dictionary<string, string> props = L2SkyBackdropMaterial.LoadProps();
        if (props == null || props.Count == 0)
            throw new InvalidOperationException("[L2Sky] " + L2SkyBackdropMaterial.SkiesJsonRelativePath
                + " is required to bake the login sky shell");
        var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<List<int>>();
        var mats = new List<Material>();
        int polys = 0;

        foreach (L2BspBrush brush in brushes)
        {
            if (brush?.polygons == null)
                continue;
            // Select the SkyZone by its L2_Skies child geometry. The exported
            // brush set also contains the main world's walls and floors.
            bool isSkyZoneBrush = false;
            foreach (L2BspPoly poly in brush.polygons)
            {
                if (L2BspPolyFlags.IsSkyZoneTexture(poly.texture))
                {
                    isSkyZoneBrush = true;
                    break;
                }
            }
            if (!isSkyZoneBrush)
                continue;
            // CSG_Subtract is the shape of a sky-room cut, never a second
            // visible shell over the additive L2_Skies geometry.
            if (string.Equals(brush.csgOper, "CSG_Subtract", StringComparison.Ordinal))
                continue;
            // Same actor-space rule as L2BrushBuilder/L2BspCsgCarver. The
            // exported vertices are PrePivot-relative, not Location-relative.
            Vector3 basePos = brush.position - brush.prePivot;
            foreach (L2BspPoly poly in brush.polygons)
            {
                if (!L2BspPolyFlags.ShouldRenderSkyPolygon(poly.polyFlags, poly.texture)
                    || poly.vertices == null || poly.vertices.Length < 3)
                    continue;
                // T3D holds brush volumes, not the resulting BSP node. FBox
                // exporters often omit a zero Location; without it, a huge
                // pre-pivot shifts the shell onto the login camera. Such a
                // volume cannot be rendered from the .t3d alone.
                if (brush.position == Vector3.zero && brush.prePivot != Vector3.zero)
                    throw new InvalidOperationException("[L2Sky] brush " + brush.name
                        + " has PrePivot but no Location in the T3D dump; export "
                        + "the original BSP node for this brush");
                // Brush279's horizontal lower disc has the same material as the
                // ring but is coplanar with the eye. It is an opaque polygon in
                // the stock mesh export, not a screen-covering gradient.
                if (poly.texture.IndexOf("HazeRing_Final", StringComparison.OrdinalIgnoreCase) >= 0
                    && Mathf.Abs(poly.normal.z) > 0.99f)
                    continue;
                if (!materials.TryGetValue(poly.texture, out Material mat))
                {
                    mat = L2SkyBackdropMaterial.Create(poly.texture, props);
                    materials.Add(poly.texture, mat);
                    mats.Add(mat);
                    triangles.Add(new List<int>());
                }
                int submesh = mats.IndexOf(mat);
                // UV divisors are the original material's diffuse USize/VSize,
                // not Unity's possibly reimported pixel dimensions.
                L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(poly.texture, props);
                if (eval.Errors.Count > 0)
                    throw new InvalidOperationException("[L2Sky] " + poly.texture + ": " + string.Join("; ", eval.Errors));
                if (eval.DiffuseUSize <= 0 || eval.DiffuseVSize <= 0)
                    throw new InvalidOperationException("[L2Sky] original U/V size missing on " + poly.texture);
                // TextureU/V projection uses the same world coordinates as
                // the brush CSG code. The PNG top row maps to Unity UV v=1.
                int start = vertices.Count;
                for (int i = 0; i < poly.vertices.Length; i++)
                {
                    Vector3 point = basePos + poly.vertices[i];
                    vertices.Add(VectorUtils.ConvertPosToUnity(point));
                    normals.Add(-new Vector3(poly.normal.y, poly.normal.z, poly.normal.x));
                    // Shared projection. The sky dome keeps the unflipped UE2 v it
                    // shipped with (BSP and water flip v for the PNG row order).
                    uvs.Add(L2BrushTexCoords.ProjectUe(poly.vertices[i], poly.origin, poly.textureU, poly.textureV,
                        eval.DiffuseUSize, eval.DiffuseVSize));
                }
                for (int i = 1; i < poly.vertices.Length - 1; i++)
                {
                    triangles[submesh].Add(start);
                    triangles[submesh].Add(start + i + 1);
                    triangles[submesh].Add(start + i);
                    triangles[submesh].Add(start);
                    triangles[submesh].Add(start + i);
                    triangles[submesh].Add(start + i + 1);
                }
                polys++;
            }
        }
        if (polys == 0)
            throw new InvalidOperationException("[L2Sky] no PF_FakeBackdrop L2_Skies polygons in " + t3dAbsolutePath);

        var mesh = new Mesh
        {
            name = "Lobby_SkyZone_PFFakeBackdrop",
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
        };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = mats.Count;
        for (int i = 0; i < mats.Count; i++)
            mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateBounds();
        if (!string.IsNullOrEmpty(t3dAbsolutePath))
        {
            string tileFolder = Path.GetDirectoryName(Path.GetDirectoryName(
                Path.GetRelativePath(Directory.GetCurrentDirectory(), t3dAbsolutePath)))?.Replace('\\', '/');
            if (tileFolder != null && tileFolder.StartsWith("Assets/", StringComparison.Ordinal))
            {
                string meshPath = tileFolder + "/SkyBackdrop_Mesh.asset";
                mesh = L2BakedAssetWriter.WriteInPlace(mesh, meshPath);
                string matFolder = tileFolder + "/Materials";
                Directory.CreateDirectory(matFolder);
                for (int i = 0; i < mats.Count; i++)
                {
                    string matPath = matFolder + "/" + mats[i].name + ".mat";
                    mats[i] = L2BakedAssetWriter.WriteInPlace(mats[i], matPath);
                }
                AssetDatabase.SaveAssets();
            }
        }
        var root = new GameObject("L2SkyBackdrop");
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        L2SkyBackdropMaterial.SetLayerRecursively(root);
        Debug.Log("[L2Sky] baked " + polys + " PF_FakeBackdrop polys from official BSP");
        return root;
    }
}
#endif
