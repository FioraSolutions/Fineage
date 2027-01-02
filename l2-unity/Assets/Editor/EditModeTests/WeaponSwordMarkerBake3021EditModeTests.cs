#if UNITY_EDITOR
using UnityEditor;
#endif
using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #3021 PR1 — weapon sword marker bake vs mesh geometry (1% span tolerance).</summary>
public sealed class WeaponSwordMarkerBake3021EditModeTests
{
    [Test]
    public void Misscaled_sockets_use_mesh_geometry_span_within_tolerance()
    {
        GameObject root = new GameObject("weapon_root");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);
        meshGo.transform.localScale = new Vector3(2f, 1f, 1f);
        meshGo.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);

        Mesh mesh = new Mesh();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f, 0.2f, 0.2f));

        Vector3 boundsMin = new Vector3(-1f, 0f, 0f);
        Vector3 boundsMax = new Vector3(1f, 0f, 0f);
        float boundsSpan = 2f;

        GameObject tipSocket = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject baseSocket = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tipSocket.transform.SetParent(meshGo.transform, false);
        baseSocket.transform.SetParent(meshGo.transform, false);
        tipSocket.transform.localPosition = new Vector3(-0.01f, 0f, 0f);
        baseSocket.transform.localPosition = new Vector3(0.01f, 0f, 0f);

        Assert.IsTrue(
            WeaponSwordMarkerBake.TryResolveMarkerLocalsOnMeshRoot(
                root.transform,
                meshGo.transform,
                mesh,
                out Vector3 tipLocal,
                out Vector3 baseLocal,
                out float referenceSpan));

        float bakedSpan = Vector3.Distance(tipLocal, baseLocal);
        Assert.AreEqual(boundsSpan, referenceSpan, 1e-4f);
        Assert.IsTrue(
            WeaponSwordMarkerBake.ValidateBakedSpan(referenceSpan, bakedSpan, out _),
            "bounds placement must match mesh geometry");

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(mesh);
    }

    [Test]
    public void Matching_socket_span_within_one_percent_is_kept()
    {
        GameObject root = new GameObject("weapon_src");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);
        meshGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        Mesh mesh = new Mesh();
        mesh.bounds = new Bounds(new Vector3(0f, 0.25f, 0f), new Vector3(0.2f, 0.5f, 0.2f));

        GameObject tipSocket = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject baseSocket = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tipSocket.transform.SetParent(meshGo.transform, false);
        baseSocket.transform.SetParent(meshGo.transform, false);
        tipSocket.transform.localPosition = new Vector3(0f, 0f, 0f);
        baseSocket.transform.localPosition = new Vector3(0f, 0.5f, 0f);

        Assert.IsTrue(
            WeaponSwordMarkerBake.TryResolveMarkerLocalsOnMeshRoot(
                root.transform,
                meshGo.transform,
                mesh,
                out Vector3 tipLocal,
                out Vector3 baseLocal,
                out float referenceSpan));

        Assert.AreEqual(0.5f, referenceSpan, 1e-4f);
        AssertVectorsApprox(new Vector3(0f, 0f, 0f), tipLocal, 1e-4f, "tip socket");
        AssertVectorsApprox(new Vector3(0f, 0.5f, 0f), baseLocal, 1e-4f, "base socket");

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(mesh);
    }

#if UNITY_EDITOR
    [Test]
    public void Bow_fbx_model_resolves_marker_span_matching_mesh_bounds()
    {
        const string fbxPath =
            "Assets/Resources/Data/Animations/LineageWeapons/Models/the_bow_of_hero_m00_wp.fbx";
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        Assert.IsNotNull(model, fbxPath);

        GameObject src = Object.Instantiate(model);
        try
        {
            MeshFilter mf = src.GetComponentInChildren<MeshFilter>();
            Assert.IsNotNull(mf);
            Assert.IsNotNull(mf.sharedMesh);

            Assert.IsTrue(
                WeaponSwordMarkerBake.TryResolveMarkerLocalsOnMeshRoot(
                    src.transform,
                    mf.transform,
                    mf.sharedMesh,
                    out Vector3 tipLocal,
                    out Vector3 baseLocal,
                    out float referenceSpan));

            float bakedSpan = Vector3.Distance(tipLocal, baseLocal);
            Assert.IsTrue(
                WeaponSwordMarkerBake.ValidateBakedSpan(referenceSpan, bakedSpan, out string err),
                err);
            Assert.Greater(referenceSpan, 0.5f);
        }
        finally
        {
            Object.DestroyImmediate(src);
        }
    }
#endif

    [Test]
    public void Geometry_marker_resolve_on_hero_sword_puts_tip_at_max_X_when_fbx_names_inverted()
    {
        GameObject root = new GameObject("the_sword_of_hero_m00_wp");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);
        Mesh mesh = new Mesh();
        mesh.vertices = new[]
        {
            new Vector3(-0.19f, 0f, 0f),
            new Vector3(0.62f, 0f, 0f),
            new Vector3(-0.19f, 0.02f, 0.01f),
            new Vector3(0.62f, 0.12f, 0.1f),
        };
        mesh.triangles = new[] { 0, 1, 2, 1, 3, 2 };
        mesh.RecalculateBounds();
        meshGo.AddComponent<MeshFilter>().sharedMesh = mesh;

        Assert.IsTrue(
            WeaponHeroEffect.TryResolveGeometryMarkerLocalsOnRoot(
                root.transform,
                out Vector3 tipLocal,
                out Vector3 baseLocal,
                out float referenceSpan));

        Assert.Greater(tipLocal.x, 0.5f, "geometry blade tip at +X");
        Assert.Less(baseLocal.x, -0.1f, "hilt/pommel at −X");
        Assert.Greater(referenceSpan, 0.7f);
        Assert.Greater(Vector3.Dot((tipLocal - baseLocal).normalized, Vector3.right), 0.98f);

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(mesh);
    }

    static void AssertVectorsApprox(Vector3 expected, Vector3 actual, float eps, string label)
    {
        Assert.Less(Vector3.Distance(expected, actual), eps, label);
    }
}