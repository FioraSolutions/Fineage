#if (UNITY_EDITOR) 
using UnityEngine;

public partial class TerrainToMesh : MonoBehaviour
{
    // BuildMeshBase / ConvertTerrain live in the partial files. The sheet is described by
    // TerrainGridSpec (grid, declared in TerrainToMesh.Core.cs); the old meshSubdivisions
    // knob is gone because the sheet size is the heightmap size.
}
#endif
