using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// FIN-475 Bug 2: the PSK effect-mesh importer must keep the authored PSK origin,
/// which is the point UE spins the mesh around. RecenterGroundRingOnYAxis used to
/// move flat meshes by minus their XZ AABB centre; for windblowin03 the AABB centre
/// is 72.75 UU away from the authored pivot, so the spinning ring orbited.
/// </summary>
public sealed class PskAuthoredPivotFin475EditModeTests
{
    const string Windblowin03Path =
        "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/windblowin03.asset";
    const string Windblowin00Path =
        "Assets/Resources/Data/Animations/LineageEffect/LineageEffectsStaticmeshes/StaticMesh/Wind/windblowin00.fbx";

    const float Tolerance = 0.001f;

    [Test]
    public void Windblowin03_area_centroid_stays_on_authored_psk_pivot_in_xz()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Windblowin03Path);
        Assert.NotNull(mesh, "windblowin03 mesh missing at " + Windblowin03Path);

        Vector3 centroid = AreaCentroid(mesh);
        Assert.AreEqual(0f, centroid.x, Tolerance,
            "windblowin03 area centroid X " + centroid.x + " is off the authored PSK pivot (0,0)");
        Assert.AreEqual(0f, centroid.z, Tolerance,
            "windblowin03 area centroid Z " + centroid.z + " is off the authored PSK pivot (0,0)");
    }

    [Test]
    public void Windblowin03_bounds_center_is_the_authored_aabb_center()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Windblowin03Path);
        Assert.NotNull(mesh, "windblowin03 mesh missing at " + Windblowin03Path);

        // PSK bbox centre UE XY (-53.238, +49.577) -> Unity (X, Z) = (-0.5324, +0.4958).
        Assert.AreEqual(-0.5324f, mesh.bounds.center.x, Tolerance, "windblowin03 bounds centre X");
        Assert.AreEqual(0.4958f, mesh.bounds.center.z, Tolerance, "windblowin03 bounds centre Z");
    }

    [Test]
    public void Windblowin00_fbx_ring_is_unchanged()
    {
        Mesh mesh = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Windblowin00Path))
        {
            if (o is Mesh m)
            {
                mesh = m;
                break;
            }
        }

        Assert.NotNull(mesh, "windblowin00 mesh missing at " + Windblowin00Path);
        Assert.AreEqual(164, mesh.vertexCount, "windblowin00 vertex count");
        // FBX path never went through the PSK importer; its ring stays centred on the origin in XY.
        Assert.AreEqual(0f, mesh.bounds.center.x, Tolerance, "windblowin00 bounds centre X");
        Assert.AreEqual(0f, mesh.bounds.center.y, Tolerance, "windblowin00 bounds centre Y");
        Assert.AreEqual(2.7045f, mesh.bounds.extents.x, Tolerance, "windblowin00 bounds extent X");
        Assert.AreEqual(2.7045f, mesh.bounds.extents.y, Tolerance, "windblowin00 bounds extent Y");
    }

    static Vector3 AreaCentroid(Mesh mesh)
    {
        Vector3[] verts = ReadVertices(mesh);
        double area = 0.0;
        Vector3 sum = Vector3.zero;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] indices = mesh.GetIndices(s);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector3 p = verts[indices[i]];
                Vector3 q = verts[indices[i + 1]];
                Vector3 r = verts[indices[i + 2]];
                float a = Vector3.Cross(q - p, r - p).magnitude * 0.5f;
                area += a;
                sum += a * (p + q + r) / 3f;
            }
        }

        Assert.Greater(area, 0.0, mesh.name + " has zero surface area");
        return sum / (float)area;
    }

    // Imported effect meshes are non-readable (m_IsReadable 0), so read the vertex
    // positions from the serialized YAML of the .asset (position is channel 0, float32x3).
    static Vector3[] ReadVertices(Mesh mesh)
    {
        if (mesh.isReadable)
        {
            return mesh.vertices;
        }

        string path = AssetDatabase.GetAssetPath(mesh);
        string[] lines = File.ReadAllLines(path);
        int vertexCount = -1;
        int positionOffset = 0;
        int strideEnd = 0;
        string hex = null;
        bool inChannels = false;
        int channel = -1;
        int channelOffset = 0;
        int channelDimension = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith("m_VertexCount:") && vertexCount < 0)
            {
                vertexCount = int.Parse(line.Substring(line.IndexOf(':') + 1).Trim());
            }

            if (line == "m_Channels:")
            {
                inChannels = true;
                continue;
            }

            if (inChannels)
            {
                if (line.StartsWith("- stream:"))
                {
                    channel++;
                    channelOffset = 0;
                    channelDimension = 0;
                }
                else if (line.StartsWith("offset:"))
                {
                    channelOffset = int.Parse(line.Substring(line.IndexOf(':') + 1).Trim());
                }
                else if (line.StartsWith("dimension:"))
                {
                    channelDimension = int.Parse(line.Substring(line.IndexOf(':') + 1).Trim()) & 0xF;
                    if (channelDimension > 0)
                    {
                        strideEnd = Mathf.Max(strideEnd, channelOffset + 4 * channelDimension);
                    }

                    if (channel == 0)
                    {
                        positionOffset = channelOffset;
                    }
                }
                else if (!line.StartsWith("format:"))
                {
                    inChannels = false;
                }
            }

            if (line.StartsWith("_typelessdata:"))
            {
                hex = line.Substring(line.IndexOf(':') + 1).Trim();
            }
        }

        Assert.IsFalse(string.IsNullOrEmpty(hex), mesh.name + " has no inline vertex data in " + path);
        int stride = (strideEnd + 3) / 4 * 4;
        var result = new Vector3[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            int o = (i * stride + positionOffset) * 2;
            result[i] = new Vector3(ReadFloat(hex, o), ReadFloat(hex, o + 8), ReadFloat(hex, o + 16));
        }

        return result;
    }

    static float ReadFloat(string hex, int charOffset)
    {
        var bytes = new byte[4];
        for (int i = 0; i < 4; i++)
        {
            bytes[i] = System.Convert.ToByte(hex.Substring(charOffset + i * 2, 2), 16);
        }

        return System.BitConverter.ToSingle(bytes, 0);
    }
}
