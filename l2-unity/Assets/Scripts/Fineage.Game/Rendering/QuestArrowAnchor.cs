using System;
using UnityEngine;

/// <summary>
/// Engine.dll <c>UCanvas::DrawQuestArrow</c> (0x10544600): pawn <c>Location</c> with <c>Z += 0.75 × CollisionHeight</c>.
/// Fineage pawn roots sit at feet; retail UE pawn <c>Location</c> is the collision centre (feet + CollisionHeight).
/// See <c>docs/interlude-ref/binaries/quest-marks-engine.md</c> §3.
/// </summary>
public static class QuestArrowAnchor
{
    /// <summary>DAT_1089a300 = 0.25 → Z offset is CollisionHeight − 0.25·CollisionHeight from UE Location.</summary>
    public const float AboveUeLocationFraction = 0.75f;

    public static Vector3 WorldPositionFromFeet(Vector3 feetWorld, float appearanceCollisionHeight)
    {
        if (appearanceCollisionHeight <= 0.0001f)
        {
            throw new InvalidOperationException(
                "[QuestArrow] Appearance.CollisionHeight is missing or zero; required for DrawQuestArrow anchor (retail engine.dll 0x10544600).");
        }

        float centreOffset = L2NameplateAnchor.CollisionHeightToUnityMeters(appearanceCollisionHeight);
        if (centreOffset <= 0.0001f)
        {
            throw new InvalidOperationException(
                $"[QuestArrow] CollisionHeight={appearanceCollisionHeight.ToString(System.Globalization.CultureInfo.InvariantCulture)} "
                + "did not convert to a positive Unity meter offset.");
        }

        return feetWorld + Vector3.up * (centreOffset + AboveUeLocationFraction * centreOffset);
    }
}