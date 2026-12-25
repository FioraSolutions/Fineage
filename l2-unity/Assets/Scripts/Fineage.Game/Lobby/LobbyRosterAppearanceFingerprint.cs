using System;

/// <summary>
/// Stable appearance key for a lobby roster row (paperdoll + face/hair + class).
/// Unchanged keys skip redundant 3D pawn teardown on roster refresh.
/// </summary>
public static class LobbyRosterAppearanceFingerprint
{
    const ulong FnvOffsetBasis = 14695981039346656037UL;
    const ulong FnvPrime = 1099511628211UL;

    public static ulong Compute(LobbyCharacter character)
    {
        if (character == null)
            return 0;

        unchecked
        {
            ulong hash = FnvOffsetBasis;
            hash = Mix(hash, (ulong)(uint)character.Id);
            hash = Mix(hash, (ulong)(uint)character.ClassId);
            hash = Mix(hash, (ulong)(uint)character.Race);
            hash = Mix(hash, (ulong)(uint)character.Sex);
            hash = Mix(hash, (ulong)(uint)character.HairStyle);
            hash = Mix(hash, (ulong)(uint)character.HairColor);
            hash = Mix(hash, (ulong)(uint)character.Face);
            hash = Mix(hash, (ulong)(uint)character.WeaponItemId);
            hash = Mix(hash, (ulong)(uint)character.WeaponEnchant);
            hash = Mix(hash, HashPaperdoll(character.Paperdoll));
            return hash;
        }
    }

    static ulong Mix(ulong hash, ulong data)
    {
        unchecked
        {
            hash ^= data;
            return hash * FnvPrime;
        }
    }

    static ulong HashPaperdoll(int[] paperdoll)
    {
        if (paperdoll == null || paperdoll.Length == 0)
            return 0;

        unchecked
        {
            ulong hash = FnvOffsetBasis;
            hash = Mix(hash, (ulong)(uint)paperdoll.Length);
            int end = Math.Min(paperdoll.Length, NetPaperdoll.Count);
            for (int i = 0; i < end; i++)
                hash = Mix(hash, (ulong)(uint)paperdoll[i]);
            return hash;
        }
    }
}