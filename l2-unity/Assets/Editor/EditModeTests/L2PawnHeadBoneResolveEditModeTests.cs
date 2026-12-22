using NUnit.Framework;
using UnityEngine;

public sealed class L2PawnHeadBoneResolveEditModeTests
{
    [Test]
    public void Score_favors_canonical_Bip01_head_over_nub()
    {
        int nub = L2PawnHeadBoneResolve.ScoreBoneName("head_nub");
        int canonical = L2PawnHeadBoneResolve.ScoreBoneName("Bip01 head");
        Assert.Greater(canonical, nub);
    }

    [Test]
    public void Resolve_picks_highest_canonical_head_when_scores_tie()
    {
        var root = new GameObject("pawn");
        try
        {
            var low = new GameObject("Bip01_head");
            low.transform.SetParent(root.transform, false);
            low.transform.localPosition = new Vector3(0f, 1f, 0f);

            var high = new GameObject("Bip01 Head");
            high.transform.SetParent(root.transform, false);
            high.transform.localPosition = new Vector3(0f, 1.5f, 0f);

            Assert.IsTrue(L2PawnHeadBoneResolve.TryResolve(root.transform, out Transform head));
            Assert.AreSame(high.transform, head);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}