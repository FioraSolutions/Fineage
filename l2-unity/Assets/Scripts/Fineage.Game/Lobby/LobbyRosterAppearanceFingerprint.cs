using System;

/// <summary>
/// Stable appearance key for a lobby roster row (paperdoll + face/hair + class).
/// Unchanged keys skip redundant 3D pawn teardown on roster refresh.
/// </summary>
public static class LobbyRosterAppearanceFingerprint
{
    public static ulong Compute(LobbyCharacter character)
    {
        if (character == null)
            return 0;

        unchecked
        {
            ulong hash = (ulong)(uint)character.Id;
            hash = hash * 31 + (ulong)(uint)character.ClassId;
            hash = hash * 31 + (ulong)(uint)character.Race;
            hash = hash * 31 + (ulong)(uint)character.Sex;
            hash = hash * 31 + (ulong)(uint)character.HairStyle;
            hash = hash * 31 + (ulong)(uint)character.HairColor;
            hash = hash * 31 + (ulong)(uint)character.Face;
            hash = hash * 31 + (ulong)(uint)character.WeaponItemId;
            hash = hash * 31 + (ulong)(uint)character.WeaponEnchant;
            hash = hash * 31 + HashPaperdoll(character.Paperdoll);
            return hash;
        }
    }

    static ulong HashPaperdoll(int[] paperdoll)
    {
        if (paperdoll == null || paperdoll.Length == 0)
            return 0;

        unchecked
        {
            ulong hash = (ulong)(uint)paperdoll.Length;
            int end = Math.Min(paperdoll.Length, NetPaperdoll.Count);
            for (int i = 0; i < end; i++)
                hash = hash * 31 + (ulong)(uint)paperdoll[i];
            return hash;
        }
    }
}