using NUnit.Framework;

/// <summary>
/// #2520: overhead say/name anchors must reject chest-height Bip01 bones and use feet + 2×CH instead.
/// </summary>
public sealed class L2OverheadAnchorHeadHeightEditModeTests
{
    [Test]
    public void Typical_npcgrp_collision_height_expects_head_near_capsule_top()
    {
        const float npcgrpHalfHeightMeters = 0.46f;
        float expected = L2NameplateAnchor.HeightFromFeet(npcgrpHalfHeightMeters, 0f);
        Assert.AreEqual(0.92f, expected, 1e-4f);
    }

    [Test]
    public void Chest_height_bone_is_rejected_for_standing_placement()
    {
        const float ch = 0.46f;
        float expected = L2NameplateAnchor.HeightFromFeet(ch, 0f);
        float chestLocalY = expected * 0.55f;
        Assert.IsFalse(L2NameplateAnchor.IsStandingHeadBoneLocalY(chestLocalY, ch));
    }

    [Test]
    public void Skull_height_bone_is_accepted()
    {
        const float ch = 0.46f;
        float expected = L2NameplateAnchor.HeightFromFeet(ch, 0f);
        float headLocalY = expected * 0.95f;
        Assert.IsTrue(L2NameplateAnchor.IsStandingHeadBoneLocalY(headLocalY, ch));
    }

    [Test]
    public void Collision_fallback_places_anchor_above_rejected_torso_bone()
    {
        const float ch = 0.46f;
        float nameOffset = L2NameplateAnchor.DefaultHeadHeightOffsetMeters;
        float feetAnchor = L2NameplateAnchor.HeightFromFeet(ch, nameOffset);
        float expected = L2NameplateAnchor.HeightFromFeet(ch, 0f);
        float chestLocalY = expected * 0.55f;
        float chestWithOffset = chestLocalY + nameOffset;
        Assert.Greater(feetAnchor, chestWithOffset);
    }
}