using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class HeavensDividerPommelEditModeTests
{
    const string PrefabPath =
        "Assets/Resources/Data/Animations/LineageWeapons/heavens_divider_m00_wp.prefab";
    const string MaterialPath =
        "Assets/Resources/Data/SysTextures/LineageWeaponsTex/Materials/heavens_divider_t00_wp.mat";

    [Test]
    public void Prefab_HasValidMeshMaterialAndSockets()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab, "Missing Heaven's Divider prefab at " + PrefabPath);

        var mf = prefab.GetComponent<MeshFilter>();
        var mr = prefab.GetComponent<MeshRenderer>();
        Assert.IsNotNull(mf, "Missing MeshFilter on heavens_divider_m00_wp.prefab");
        Assert.IsNotNull(mf.sharedMesh, "Missing sharedMesh on heavens_divider_m00_wp.prefab");
        Assert.IsNotNull(mr, "Missing MeshRenderer on heavens_divider_m00_wp.prefab");
        Assert.IsNotNull(mr.sharedMaterial, "Missing sharedMaterial on heavens_divider_m00_wp.prefab");

        Assert.IsNotNull(prefab.transform.Find("Sword_Base"), "Missing Sword_Base socket");
        Assert.IsNotNull(prefab.transform.Find("Sword_Tip"), "Missing Sword_Tip socket");
    }

    [Test]
    public void Material_MatchesInterludeShaderContract()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Assert.IsNotNull(mat, "Missing Heaven's Divider material at " + MaterialPath);
        Assert.IsNotNull(mat.shader, "Missing shader on heavens_divider_t00_wp.mat");
        Assert.AreEqual("L2/World/ActorEnvSpecular", mat.shader.name);
        Assert.IsNotNull(mat.GetTexture("_BaseMap"), "Missing _BaseMap");
        Assert.IsNotNull(mat.GetTexture("_EnvMap"), "Missing _EnvMap");
        Assert.IsNotNull(mat.GetTexture("_SpecMask"), "Missing _SpecMask");
        Assert.AreEqual(0f, mat.GetFloat("_Cull"), 0.001f, "Expected TwoSided (_Cull = 0)");
        Assert.AreEqual(0f, mat.GetFloat("_AlphaClip"), 0.001f, "Expected opaque (_AlphaClip = 0)");
        Assert.AreEqual(1f, mat.GetFloat("_SpecFromAlpha"), 0.001f, "Expected _SpecFromAlpha = 1");
    }

    [Test]
    public void Mesh_PommelHas3DThicknessAndValidUvsAndNormals()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.IsNotNull(prefab);
        var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
        Assert.IsNotNull(mesh);

        var verts = mesh.vertices;
        var uvs = mesh.uv;
        var normals = mesh.normals;
        Assert.AreEqual(verts.Length, uvs.Length, "UV array must cover every vertex");
        Assert.AreEqual(verts.Length, normals.Length, "Normal array must cover every vertex");

        // Blade extends toward -X (~-0.774) and pommel extends toward +X (~+0.133..+0.164) in Unity space
        // (sign-invariant check: identify the handle/pommel end as the shorter X extreme).
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        for (int i = 0; i < verts.Length; i++)
        {
            if (verts[i].x < minX) minX = verts[i].x;
            if (verts[i].x > maxX) maxX = verts[i].x;
        }
        bool pommelAtPositiveX = Mathf.Abs(maxX) < Mathf.Abs(minX);

        int pommelCount = 0;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        for (int i = 0; i < verts.Length; i++)
        {
            var v = verts[i];
            var uv = uvs[i];
            Assert.IsTrue(uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f,
                "Out-of-range UV at vertex " + i + ": " + uv);
            Assert.Greater(normals[i].sqrMagnitude, 0.5f,
                "Degenerate normal at vertex " + i);

            bool inPommel = pommelAtPositiveX ? v.x > 0.133f : v.x < -0.133f;
            if (inPommel)
            {
                pommelCount++;
                if (v.z < minZ) minZ = v.z;
                if (v.z > maxZ) maxZ = v.z;
            }
        }

        Assert.GreaterOrEqual(pommelCount, 12,
            "Expected sculpted 3D pommel vertices beyond handle end");
        float zSpan = maxZ - minZ;
        Assert.GreaterOrEqual(zSpan, 0.015f,
            "Heaven's Divider pommel must be 3D (Z span >= 0.015m), got " + zSpan);
        Assert.GreaterOrEqual(maxZ, 0.010f, "Pommel must have +Z volume");
        Assert.LessOrEqual(minZ, -0.010f, "Pommel must have -Z volume");
    }
}
