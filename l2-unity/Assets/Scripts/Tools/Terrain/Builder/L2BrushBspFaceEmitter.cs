#if UNITY_EDITOR
using System.Collections.Generic;
using Fineage.TerrainBsp;
using UnityEngine;

/// <summary>Shared BSP face tessellation for <see cref="L2BrushBuilder"/> and EditMode tests.</summary>
public static class L2BrushBspFaceEmitter
{
    public static void EmitWorldFace(
        Vector3[] localVerts,
        Vector3[] worldVerts,
        L2BspPoly poly,
        Material material,
        float textureWidth,
        float textureHeight,
        bool solidCollider,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> renderTriangles,
        List<int> colliderVertexIndices,
        out int colliderSpanStart)
    {
        colliderSpanStart = vertices.Count;
        int vertexCount = worldVerts.Length;
        Vector3 faceNormal = L2BrushBspWindingPolicy.ResolveFaceNormal(worldVerts, poly.normal);
        bool secondForRender = L2BrushBspWindingPolicy.ShouldEmitSecondRenderingWinding(
            poly.polyFlags, material, poly.texture);
        bool secondForCollider = L2BrushBspWindingPolicy.ShouldEmitColliderBackCopy(solidCollider);

        AppendFan(localVerts, worldVerts, poly, textureWidth, textureHeight, faceNormal,
            reverseWinding: false, vertices, normals, uvs, renderTriangles);

        if (secondForRender || secondForCollider)
        {
            AppendFan(localVerts, worldVerts, poly, textureWidth, textureHeight, -faceNormal,
                reverseWinding: true, vertices, normals, uvs,
                secondForRender ? renderTriangles : null);
        }

        if (solidCollider)
        {
            for (int i = colliderSpanStart; i < vertices.Count; i++)
                colliderVertexIndices.Add(i);
        }
    }

    static void AppendFan(
        Vector3[] localVerts,
        Vector3[] worldVerts,
        L2BspPoly poly,
        float textureWidth,
        float textureHeight,
        Vector3 normal,
        bool reverseWinding,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> renderTriangles)
    {
        int start = vertices.Count;
        int count = worldVerts.Length;
        for (int i = 0; i < count; i++)
        {
            vertices.Add(worldVerts[i]);
            normals.Add(normal);
            uvs.Add(L2BrushTexCoords.Project(localVerts[i], poly.origin, poly.textureU, poly.textureV, textureWidth, textureHeight));
        }

        if (renderTriangles == null)
            return;

        for (int i = 1; i < count - 1; i++)
        {
            if (!reverseWinding)
            {
                renderTriangles.Add(start);
                renderTriangles.Add(start + i);
                renderTriangles.Add(start + i + 1);
            }
            else
            {
                renderTriangles.Add(start);
                renderTriangles.Add(start + i + 1);
                renderTriangles.Add(start + i);
            }
        }
    }
}
#endif