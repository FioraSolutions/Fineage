#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Legacy ProBuilder path — pending Nikita's OK to delete (#2274 step 5).
/// `Build(Brush[])` (the old editor-importer model: per-poly GameObjects via
/// createProbuilderMesh in L2BrushBuilder.Paint.Helpers.cs, with its own
/// GetMaterialForTexture/GenerateTris) has NO callers: the only live entry is
/// BuildBrushesFromT3d → BuildMerged, and materials now resolve through
/// L2BrushMaterialResolver. Delete together with Paint.Helpers.cs (and the
/// Model/Brush.cs + Poly/PolyData types it is the only consumer of) once
/// Nikita confirms nothing in the editor still invokes it. Left in place —
/// not deleted — until that OK, per the card's instruction.
/// </summary>
public partial class L2BrushBuilder
{
    // Legacy JSON/ProBuilder brush path kept for the Shnok menu entry until
    // Nikita approves removing it (#2274 step 5). The tile bake uses
    // BuildBrushesFromT3d -> BuildMerged instead.
    static GameObject Build(Brush[] brushes) {
        GameObject brushContainer = new GameObject("Brushes");

        foreach(Brush b in brushes) {
            if(b.position == Vector3.zero) {
                // Debug.LogWarning(b.name + " position is null");
                continue;
            }
            if(b.polyFlags != null) {
                List<string> polyFlags = new List<string>(b.polyFlags);
                if (polyFlags.Contains("PF_Invisible")) {
                    continue;
                }
                if (polyFlags.Contains("PF_NotSolid")) {
                    continue;
                }
            }

            GameObject brush = new GameObject(b.name);
            brush.transform.parent = brushContainer.transform;
            brush.transform.position = VectorUtils.ConvertPosToUnity(b.position) - VectorUtils.ConvertPosToUnity(b.prePivot);

            // Debug.Log(b.name);
            Model model = b.model;
            Poly poly = model.poly;

            for(int i = 0; i < poly.polyData.Length; i++) {
                PolyData polyData = poly.polyData[i];

                // Adjust verticles
                for(int p = 0; p < polyData.vertices.Length; p++) {
                    polyData.vertices[p] = VectorUtils.ConvertPosToUnity(polyData.vertices[p]);
                }

                List<string> pPolyFlags = new List<string>(polyData.polyFlags);

                // FakeBackdrop is the UE2 environment pass, not a textured
                // solid wall. It is drawn separately from the BSP geometry.
                if(pPolyFlags.Contains("PF_Invisible") || pPolyFlags.Contains("PF_NotSolid")
                    || pPolyFlags.Contains("PF_FakeBackdrop")) {
                    continue;
                }
                
                if(b.csgOper == "CSG_Subtract") {
                    // Only draw bottom face
                    // if (i != poly.polyData.Length - 1) {
                    //continue;
                    //}
                }

                //GameObject mesh = createMesh(b.csgOper, polyData);

                GameObject mesh = createProbuilderMesh(b.csgOper, polyData, i);
                mesh.transform.parent = brush.transform;
                mesh.transform.localPosition = Vector3.zero;
            }
        }

        return brushContainer;
    }
}
#endif
