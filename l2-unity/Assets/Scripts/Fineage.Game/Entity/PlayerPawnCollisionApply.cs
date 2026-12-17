using System;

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
}