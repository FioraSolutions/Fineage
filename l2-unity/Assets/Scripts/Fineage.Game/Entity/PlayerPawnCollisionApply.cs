using System;
using UnityEngine;

/// <summary>
/// One shared path for player pawn collision cylinders on <see cref="Appearance"/>.
/// Packet/UserInfo/CharInfo values win when present; otherwise the Mobius class template
/// (<see cref="PlayerClassCollisionTable"/>) supplies the CharInfo appearance doubles.
/// Missing class rows throw; nothing invents a default height.
/// </summary>
public static class PlayerPawnCollisionApply
{
    public static void Ensure(Appearance appearance, int classId, int sex)
    {
        if (appearance == null)
            throw new ArgumentNullException(nameof(appearance));

        if (appearance.CollisionHeight > 0.0001f && appearance.CollisionRadius > 0.0001f)
            return;

        PlayerClassCollisionTable.Require(classId, sex, out float heightUu, out float radiusUu);
        if (appearance.CollisionHeight <= 0.0001f)
            appearance.CollisionHeight = heightUu;
        if (appearance.CollisionRadius <= 0.0001f)
            appearance.CollisionRadius = radiusUu;

        if (appearance.CollisionHeight <= 0.0001f || appearance.CollisionRadius <= 0.0001f)
        {
            throw new InvalidOperationException(
                "[PlayerPawnCollision] Appearance collision incomplete after class template apply (class_id="
                + classId
                + ").");
        }
    }

    /// <summary>Copies collision fields from a parsed packet bag, then fills any gap from the class template.</summary>
    public static void MergePacketThenEnsure(Appearance target, Appearance fromPacket, int classId, int sex)
    {
        if (target == null)
            throw new ArgumentNullException(nameof(target));

        if (fromPacket != null)
        {
            if (fromPacket.CollisionHeight > 0.0001f)
                target.CollisionHeight = fromPacket.CollisionHeight;
            if (fromPacket.CollisionRadius > 0.0001f)
                target.CollisionRadius = fromPacket.CollisionRadius;
        }

        Ensure(target, classId, sex);
    }

    /// <summary>
    /// Applies retail collision cylinder dimensions to the pawn's <see cref="CharacterController"/> (feet root).
    /// skinWidth follows the PhysX guideline (~10% of radius, 1..2 cm) instead of the 8 cm prefab default, and the
    /// center is raised by skinWidth so the contact bottom of the controller (center.y - height/2 - skinWidth) is at the
    /// feet root y = 0. Otherwise the first Move lifts the root by skinWidth and the pawn floats above the floor.
    /// </summary>
    public static void BindCharacterController(GameObject go, Appearance appearance)
    {
        if (go == null)
            throw new ArgumentNullException(nameof(go));
        if (appearance == null)
            throw new ArgumentNullException(nameof(appearance));

        CharacterController cc = go.GetComponent<CharacterController>();
        if (cc == null)
            return;

        if (appearance.CollisionHeight <= 0.0001f || appearance.CollisionRadius <= 0.0001f)
        {
            throw new InvalidOperationException(
                "[PlayerPawnCollision] BindCharacterController requires CollisionHeight and CollisionRadius on Appearance.");
        }

        float height = L2NameplateAnchor.CollisionHeightToUnityMeters(appearance.CollisionHeight);
        float radius = CollisionRadiusToUnityMeters(appearance.CollisionRadius);
        cc.height = Mathf.Max(height, radius * 2f);
        cc.radius = radius;
        cc.skinWidth = SkinWidthForRadius(radius);
        cc.center = new Vector3(0f, cc.height * 0.5f + cc.skinWidth, 0f);
    }

    public static float SkinWidthForRadius(float radius)
    {
        return Mathf.Clamp(radius * 0.1f, 0.01f, 0.02f);
    }

    public static float CollisionRadiusToUnityMeters(float collisionRadius)
    {
        if (collisionRadius <= 0.0001f)
            return 0f;

        if (collisionRadius > 2.5f)
            return collisionRadius / L2WorldUnits.UuPerMeter;

        return collisionRadius;
    }
}