using NUnit.Framework;

/// <summary>
/// #2520: overhead anchors must not trust head bones below Interlude capsule top.
/// </summary>
public sealed class L2OverheadAnchorHeadHeightEditModeTests
{
    [Test]
    public void Capsule_top_matches_feet_plus_two_collision_half_heights()
    {
        const float npcgrpHalfHeightMeters = 0.46f;
        Assert.AreEqual(0.92f, L2NameplateAnchor.CapsuleTopLocalYFromFeet(npcgrpHalfHeightMeters), 1e-4f);
    }

    [Test]
    public void Bone_below_capsule_top_is_not_trusted()
    {
        const float ch = 0.46f;
        float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(ch);
        float chest = top * 0.55f;
        Assert.IsFalse(L2NameplateAnchor.ShouldTrustHeadBoneForOverhead(chest, ch));
    }

    [Test]
    public void Bone_at_skull_height_is_trusted()
    {
        const float ch = 0.46f;
        float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(ch);
        Assert.IsTrue(L2NameplateAnchor.ShouldTrustHeadBoneForOverhead(top * 0.98f, ch));
    }

    [Test]
    public void Hunched_head_slightly_below_top_but_within_tolerance_is_trusted()
    {
        const float ch = 0.46f;
        float top = L2NameplateAnchor.CapsuleTopLocalYFromFeet(ch);
        float hunched = top - L2NameplateAnchor.HeadBoneBelowCapsuleTopToleranceMeters * 0.5f;
        Assert.IsTrue(L2NameplateAnchor.ShouldTrustHeadBoneForOverhead(hunched, ch));
    }

    [Test]
    public void Quadruped_head_below_biped_capsule_top_is_trusted_when_no_collision_height()
    {
        Assert.IsTrue(L2NameplateAnchor.ShouldTrustHeadBoneForOverhead(0.2f, 0f));
    }

    [Test]
    public void Capsule_fallback_sits_above_rejected_chest_bone()
    {
        const float ch = 0.46f;
        float nameOffset = L2NameplateAnchor.DefaultHeadHeightOffsetMeters;
        float capsuleAnchor = L2NameplateAnchor.HeightFromFeet(ch, nameOffset);
        float chest = L2NameplateAnchor.CapsuleTopLocalYFromFeet(ch) * 0.55f + nameOffset;
        Assert.Greater(capsuleAnchor, chest);
    }
}