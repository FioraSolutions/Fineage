using System;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2078 / #2336: DrawQuestArrow anchor uses retail CollisionHeight (engine.dll 0x10544600), not a constant Y.
/// </summary>
public sealed class QuestArrowAnchorEditModeTests
{
    [Test]
    public void Orc_collision_height_places_arrow_higher_than_human()
    {
        // Typical Interlude UserInfo collision cylinder half-heights in UU (CharInfo / UserInfo packet).
        const float humanUu = 23.0f;
        const float orcUu = 31.0f;
        Vector3 feet = Vector3.zero;
        Vector3 human = QuestArrowAnchor.WorldPositionFromFeet(feet, humanUu);
        Vector3 orc = QuestArrowAnchor.WorldPositionFromFeet(feet, orcUu);
        Assert.Greater(orc.y, human.y);
        Assert.AreEqual(QuestArrowAnchor.AboveUeLocationFraction, 0.75f);
    }

    [Test]
    public void Missing_collision_height_throws()
    {
        Assert.Throws<InvalidOperationException>(() => QuestArrowAnchor.WorldPositionFromFeet(Vector3.zero, 0f));
    }

    [Test]
    public void Anchor_is_feet_plus_ue_location_plus_retail_fraction()
    {
        const float uu = 24.0f;
        float centre = L2NameplateAnchor.CollisionHeightToUnityMeters(uu);
        Vector3 anchor = QuestArrowAnchor.WorldPositionFromFeet(Vector3.zero, uu);
        Assert.AreEqual(centre + QuestArrowAnchor.AboveUeLocationFraction * centre, anchor.y, 1e-5f);
    }
}