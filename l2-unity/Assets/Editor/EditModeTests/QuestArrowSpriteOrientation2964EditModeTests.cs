using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2964: Quest compass base (e_u088_a) horizontal Core/CoreGl/XtalGl sprites lie on PTDU_Normal when polar phi=90°.
/// </summary>
public sealed class QuestArrowSpriteOrientation2964EditModeTests
{
    const string Root = "Assets/Resources/Data/Effects/e_u088_a/";
    const float PtduNormal = 2f;

    static void AssertHorizontalNormal(string path)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Assert.IsNotNull(m, path);
        Assert.AreEqual(PtduNormal, m.GetFloat("_OrientationMode"), 1e-4f, path + " _OrientationMode");
        Vector4 n = m.GetVector("_SurfaceNormals");
        Assert.AreEqual(0f, n.x, 1e-4f, path + " _SurfaceNormals.x");
        Assert.AreEqual(1f, n.y, 1e-4f, path + " _SurfaceNormals.y");
        Assert.AreEqual(0f, n.z, 1e-4f, path + " _SurfaceNormals.z");
    }

    [Test]
    public void CoreGl_Core_and_XtalGl_sprites_use_PTDU_Normal()
    {
        AssertHorizontalNormal(Root + "SpriteEmitter10.mat");
        AssertHorizontalNormal(Root + "SpriteEmitter11.mat");
        AssertHorizontalNormal(Root + "SpriteEmitter12.mat");
    }

    [Test]
    public void RingGl_keeps_authored_PTDU_Normal()
    {
        AssertHorizontalNormal(Root + "SpriteEmitter15.mat");
    }
}