#if (UNITY_EDITOR) 
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class TerrainToMesh : MonoBehaviour
{
    public Terrain terrain;
    public GameObject dest;

    /// <summary>
    /// The tile sheet this mesh covers. Its size comes from the tile heightmap, never
    /// from a constant: the vertex/triangle/UV counts and the index format are all
    /// derived from it.
    /// </summary>
    public TerrainGridSpec grid;
    /// <summary>When heights are supplied, the mesh uses a 257×257 retail vertex grid.</summary>
    public TerrainRetailVertexGrid retailGrid;
    public bool useRetailVertexGrid;
    public float[] retailLocalHeights;
    public int[] quadVisibilityBitmap;
    public bool applyQuadVisibilityHoles;

    // Start is called before the first frame update

    public void BuildMeshBase() {
        Mesh planeMesh = new Mesh();
        IndexFormat indexFormat = useRetailVertexGrid ? retailGrid.IndexFormat : grid.IndexFormat;
        planeMesh.indexFormat = indexFormat;
        if (useRetailVertexGrid) {
            SetVerticesRetail(planeMesh, retailGrid);
            SetTriangles(planeMesh, retailGrid);
            SetUVsRetail(planeMesh, retailGrid);
        } else {
            SetVertices(planeMesh, grid);
            SetTriangles(planeMesh, grid);
            SetUVs(planeMesh, grid);
        }

        var meshFilter = dest.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = planeMesh;
        var meshRenderer = dest.AddComponent<MeshRenderer>();
        Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        meshRenderer.material = material;

        Vector3 meshScale = new Vector3(terrain.terrainData.size.x, 1, terrain.terrainData.size.z);
        dest.transform.localScale = meshScale;
        dest.transform.position = terrain.transform.position;
    }

    private void SetVertices(Mesh mesh, TerrainGridSpec spec) {
        Vector3[] vertices = new Vector3[spec.VertexCount];
        // TerrainInfo ToWorld basis is Scale on the quad axes; the sheet is the unit
        // square here and the tile transform (prefab scale/position) places it in the
        // world, so one tile step is exactly 1 grid unit.
        float stepX = 1f / spec.QuadsX;
        float stepZ = 1f / spec.QuadsY;
        int i = 0;
        for (int z = 0; z < spec.Height; z++) {
            for (int x = 0; x < spec.Width; x++) {
                vertices[i] = new Vector3(x * stepX, 0, z * stepZ);
                i++;
            }
        }
        mesh.vertices = vertices;
    }

    private void SetVerticesRetail(Mesh mesh, TerrainRetailVertexGrid spec) {
        Vector3[] vertices = new Vector3[spec.VertexCount];
        float stepX = 1f / spec.QuadsX;
        float stepZ = 1f / spec.QuadsY;
        int i = 0;
        for (int z = 0; z < spec.VertexHeight; z++) {
            for (int x = 0; x < spec.VertexWidth; x++) {
                vertices[i] = new Vector3(x * stepX, 0, z * stepZ);
                i++;
            }
        }
        mesh.vertices = vertices;
    }

    private void SetUVsRetail(Mesh mesh, TerrainRetailVertexGrid spec) {
        Vector2[] uvs = new Vector2[spec.VertexCount];
        int i = 0;
        for (int z = 0; z < spec.VertexHeight; z++) {
            for (int x = 0; x < spec.VertexWidth; x++) {
                uvs[i] = spec.MeshUv(x, z);
                i++;
            }
        }
        mesh.uv = uvs;
    }
}
#endif
