#if UNITY_EDITOR
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Refs #2011 — drop weapon scale uses mesh axis when sword markers disagree with geometry.</summary>
public sealed class ItemDropWeaponScale2011EditModeTests
{
    const float BladeMeshMeters = 0.75f;
    const float StaleMarkerSpanMeters = 0.00263f;

    [Test]
    public void Valid_markers_within_one_percent_use_marker_world_span()
    {
        GameObject visual = CreateWeaponVisual(BladeMeshMeters, markerSpanMeters: BladeMeshMeters);
        try
        {
            Assert.IsTrue(
                WeaponSwordMarkerBake.TryResolveBladeWorldSpan(visual, out float span, out string source));
            Assert.AreEqual(BladeMeshMeters, span, 1e-4f);
            Assert.That(source, Does.Contain(WeaponSwordMarkerBake.SwordTipName));
        }
        finally
        {
            Object.DestroyImmediate(visual);
        }
    }

    [Test]
    public void Stale_markers_log_error_and_fall_back_to_mesh_axis()
    {
        GameObject visual = CreateWeaponVisual(BladeMeshMeters, markerSpanMeters: StaleMarkerSpanMeters);
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponSwordMarkerBake\\].*" + WeaponSwordMarkerBake.SwordBaseName + "/" +
                    WeaponSwordMarkerBake.SwordTipName + ".*using mesh axis"));

            Assert.IsTrue(
                WeaponSwordMarkerBake.TryResolveBladeWorldSpan(visual, out float span, out string source));
            Assert.AreEqual(BladeMeshMeters, span, 1e-4f);
            Assert.AreEqual("meshAxis", source);
        }
        finally
        {
            Object.DestroyImmediate(visual);
        }
    }

    [Test]
    public void ScaleWeapon_with_stale_markers_does_not_explode_to_sixty_four_times_scale()
    {
        GameObject visual = CreateWeaponVisual(BladeMeshMeters, markerSpanMeters: StaleMarkerSpanMeters);
        var aligner = new ItemDropWeaponAligner(new ItemDropGrpCatalog(null));
        try
        {
            LogAssert.Expect(
                LogType.Error,
                new Regex(
                    "\\[WeaponSwordMarkerBake\\].*" + WeaponSwordMarkerBake.SwordBaseName + "/" +
                    WeaponSwordMarkerBake.SwordTipName));

            aligner.ScaleWeapon(visual, itemId: 5284);

            float axis = Mathf.Max(visual.transform.localScale.x, visual.transform.localScale.y, visual.transform.localScale.z);
            Assert.Less(axis, 2f, "stale markers must not drive a ~64× scale clamp");
            Assert.Greater(axis, 0.05f, "drop should shrink toward target size, not vanish");
        }
        finally
        {
            Object.DestroyImmediate(visual);
        }
    }

    static GameObject CreateWeaponVisual(float meshLongAxisMeters, float markerSpanMeters)
    {
        GameObject root = new GameObject("drop_weapon_test");
        GameObject meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        Mesh mesh = new Mesh();
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(meshLongAxisMeters, 0.05f, 0.05f));
        mf.sharedMesh = mesh;

        float half = markerSpanMeters * 0.5f;
        GameObject tip = new GameObject(WeaponSwordMarkerBake.SwordTipName);
        GameObject bladeBase = new GameObject(WeaponSwordMarkerBake.SwordBaseName);
        tip.transform.SetParent(root.transform, false);
        bladeBase.transform.SetParent(root.transform, false);
        bladeBase.transform.localPosition = new Vector3(-half, 0f, 0f);
        tip.transform.localPosition = new Vector3(half, 0f, 0f);

        return root;
    }
}
#endif