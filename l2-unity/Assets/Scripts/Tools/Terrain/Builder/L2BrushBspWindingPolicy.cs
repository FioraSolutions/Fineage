#if UNITY_EDITOR
using System;
using Fineage.TerrainBsp;
using UnityEngine;

/// <summary>
/// UE2 BSP brush render winding (#2447 / #1855): align the front fan to the authored polygon
/// normal; add an explicit back fan when PF_TwoSided or the texture's UE2 Shader.TwoSided
/// props mark the surface two-sided and the bound material still backface-culls. Collider
/// back copies are decided separately so collider cleanup can land later.
/// </summary>
public static class L2BrushBspWindingPolicy
{
    const float NormalEps = 1e-6f;

    public static Vector3 ResolveFaceNormal(Vector3[] worldVerts, Vector3 authoredNormal)
    {
        if (worldVerts == null || worldVerts.Length < 3)
            return Vector3.up;

        Vector3 nrm = Vector3.Cross(worldVerts[1] - worldVerts[0], worldVerts[2] - worldVerts[0]);
        for (int i = 3; nrm.sqrMagnitude < NormalEps && i < worldVerts.Length; i++)
            nrm = Vector3.Cross(worldVerts[1] - worldVerts[0], worldVerts[i] - worldVerts[0]);
        if (nrm.sqrMagnitude < NormalEps)
            return authoredNormal.sqrMagnitude > NormalEps ? authoredNormal.normalized : Vector3.up;

        nrm.Normalize();
        if (authoredNormal.sqrMagnitude > NormalEps)
        {
            Vector3 authored = authoredNormal.normalized;
            if (Vector3.Dot(nrm, authored) < 0f)
                nrm = -nrm;
            // Retail polys store the UE2 plane normal; fan winding from CSG pieces can be
            // perpendicular to that vector on quads — trust authored when still misaligned.
            if (Vector3.Dot(nrm, authored) < 0.99f)
                nrm = authored;
        }

        return nrm;
    }

    /// <summary>
    /// When false, only the front winding is added to render submeshes.
    /// </summary>
    public static bool ShouldEmitSecondRenderingWinding(string[] polyFlags, Material material, string textureReference)
    {
        if (MaterialUsesCullOff(material))
            return false;

        if (L2BspPolyFlags.Contains(polyFlags, "PF_TwoSided"))
            return true;

        return TextureShaderMarksTwoSided(textureReference);
    }

    /// <summary>
    /// Solid BSP faces keep dual-sided collider hull vertices until collider cleanup (#2447 follow-up).
    /// </summary>
    public static bool ShouldEmitColliderBackCopy(bool solidCollider) => solidCollider;

    public static bool MaterialUsesCullOff(Material material)
    {
        if (material == null || !material.HasProperty("_Cull"))
            return false;
        return material.GetFloat("_Cull") < 0.5f;
    }

    public static bool TextureShaderMarksTwoSided(string textureReference)
    {
        if (string.IsNullOrEmpty(textureReference))
            return false;
        int dot = textureReference.LastIndexOf('.');
        string shortName = dot >= 0 ? textureReference.Substring(dot + 1) : textureReference;
        return L2TwoSidedMaterials.TryResolve(shortName, out bool twoSided) && twoSided;
    }

    public struct RenderableFaceAudit
    {
        public int RenderablePolygons;
        public int PfTwoSidedFlag;
        public int MaterialTwoSided;
        public int NeedsExplicitBackWinding;
    }

    /// <summary>Counts for bake reports: PF_TwoSided vs shader TwoSided on the texture material.</summary>
    public static RenderableFaceAudit AuditRenderableFaces(
        System.Collections.Generic.IReadOnlyList<L2BspBrush> brushes,
        System.Collections.Generic.IReadOnlyDictionary<string, Material> matByTexture)
    {
        var audit = new RenderableFaceAudit();
        if (brushes == null)
            return audit;
        for (int bi = 0; bi < brushes.Count; bi++)
        {
            L2BspBrush brush = brushes[bi];
            if (brush == null || !string.Equals(brush.csgOper, L2BspCsgCarver.CsgAdd, StringComparison.Ordinal))
                continue;
            if (L2BspCsgCarver.UnusableReason(brush) != null)
                continue;
            foreach (L2BspPoly pd in brush.polygons ?? Array.Empty<L2BspPoly>())
            {
                if (pd?.vertices == null || pd.vertices.Length < 3)
                    continue;
                if (!L2BspPolyFlags.ShouldRenderPolygon(pd.polyFlags, pd.texture))
                    continue;
                if (!L2BspPolyFlags.IsBrushTextureRenderable(pd.texture))
                    continue;
                audit.RenderablePolygons++;
                bool pf = L2BspPolyFlags.Contains(pd.polyFlags, "PF_TwoSided");
                if (pf)
                    audit.PfTwoSidedFlag++;
                bool matTwo = TextureShaderMarksTwoSided(pd.texture);
                if (matTwo)
                    audit.MaterialTwoSided++;
                Material mat = matByTexture != null && matByTexture.TryGetValue(pd.texture, out Material m) ? m : null;
                if (ShouldEmitSecondRenderingWinding(pd.polyFlags, mat, pd.texture))
                    audit.NeedsExplicitBackWinding++;
            }
        }

        return audit;
    }
}
#endif