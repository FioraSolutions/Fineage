using NUnit.Framework;
using UnityEngine;

/// <summary>Regression guards for #2042 cluster unifications on dev.</summary>
public sealed class DuplicatePaths2042EditModeTests
{
    [Test]
    public void MaterialHasCommittedAlphaTest_matches_keyword_and_toggle()
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Assert.IsFalse(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat));

        mat.SetFloat("_AlphaClip", 1f);
        mat.EnableKeyword("_ALPHATEST_ON");
        Assert.IsTrue(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat));

        mat.SetFloat("_AlphaClip", 0f);
        Assert.IsFalse(L2Ue2MaterialApply.MaterialHasCommittedAlphaTest(mat));

        Object.DestroyImmediate(mat);
    }

    [Test]
    public void ItemIconIndex_loads_a_known_committed_icon()
    {
        Assert.IsTrue(
            ItemIconIndex.TryLoadTexture("icon.etc_adena_i00", out Texture2D tex, out string error),
            error);
        Assert.IsNotNull(tex);
    }
}