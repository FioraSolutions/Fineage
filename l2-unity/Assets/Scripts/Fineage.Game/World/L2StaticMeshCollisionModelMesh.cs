using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Committed UE2 StaticMesh <c>CollisionModel</c> geometry extracted from retail .usx
/// (see tools/interlude-extract/ExportStaticMeshCollisionModels.java).
/// </summary>
public static class L2StaticMeshCollisionModelMesh
{
    public const string RelativeRoot = "Data/Meta/StaticMeshes/collision-models";
    static readonly byte[] Magic = { (byte)'L', (byte)'2', (byte)'C', (byte)'M' };
    const int Version = 1;

    static string BlobPath(string meshRef)
    {
        if (string.IsNullOrEmpty(meshRef))
            return null;
        string rel = meshRef.Replace('.', Path.DirectorySeparatorChar) + ".l2cm";
        return Path.Combine(Application.streamingAssetsPath, RelativeRoot, rel);
    }

    public static bool TryLoad(string meshRef, out Mesh mesh)
    {
        mesh = null;
        string path = BlobPath(meshRef);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return false;

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e)
        {
            Debug.LogError("[StaticMeshCollider] cannot read collision model " + path + ": " + e.Message);
            return false;
        }

        if (bytes.Length < 16
            || bytes[0] != Magic[0] || bytes[1] != Magic[1] || bytes[2] != Magic[2] || bytes[3] != Magic[3])
        {
            Debug.LogError("[StaticMeshCollider] " + meshRef + ": invalid collision model magic in " + path);
            return false;
        }

        int offset = 4;
        int version = ReadInt32(bytes, ref offset);
        if (version != Version)
        {
            Debug.LogError("[StaticMeshCollider] " + meshRef + ": unsupported collision model version " + version
                + " in " + path);
            return false;
        }

        int vertCount = ReadInt32(bytes, ref offset);
        int indexCount = ReadInt32(bytes, ref offset);
        if (vertCount < 3 || indexCount < 3 || (indexCount % 3) != 0)
        {
            Debug.LogError("[StaticMeshCollider] " + meshRef + ": bad collision model counts in " + path
                + " (verts=" + vertCount + " indices=" + indexCount + ")");
            return false;
        }

        int vertBytes = vertCount * 12;
        int indexBytes = indexCount * 4;
        if (offset + vertBytes + indexBytes > bytes.Length)
        {
            Debug.LogError("[StaticMeshCollider] " + meshRef + ": truncated collision model in " + path);
            return false;
        }

        var vertices = new Vector3[vertCount];
        for (int i = 0; i < vertCount; i++)
        {
            float x = ReadFloat(bytes, ref offset);
            float y = ReadFloat(bytes, ref offset);
            float z = ReadFloat(bytes, ref offset);
            vertices[i] = new Vector3(x, y, z);
        }

        var triangles = new int[indexCount];
        for (int i = 0; i < indexCount; i++)
            triangles[i] = ReadInt32(bytes, ref offset);

        mesh = new Mesh
        {
            name = meshRef + "_CollisionModel",
            indexFormat = vertCount > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16,
        };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return true;
    }

    public static void RequireBlob(string meshRef)
    {
        if (!TryLoad(meshRef, out _))
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] missing collision model blob for '" + meshRef
                + "' (run tools/interlude-extract/export_staticmesh_collision_models.sh)");
        }
    }

    static int ReadInt32(byte[] bytes, ref int offset)
    {
        int v = BitConverter.ToInt32(bytes, offset);
        offset += 4;
        return v;
    }

    static float ReadFloat(byte[] bytes, ref int offset)
    {
        float v = BitConverter.ToSingle(bytes, offset);
        offset += 4;
        return v;
    }
}