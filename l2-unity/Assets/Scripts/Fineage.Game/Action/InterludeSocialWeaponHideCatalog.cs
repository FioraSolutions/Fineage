using UnityEngine;

/// <summary>
/// Engine <c>Pawn.PcSocialHideRightWeapon[20]</c> / <c>PcSocialHideLeftWeapon[20]</c> from decrypted Interlude
/// <c>system/LineageWarrior.int</c> (same value in all 14 body sections; see Engine.u Pawn.uc:377–380).
/// Array index = wire <c>SocialAction</c> id (Mobius gesture ids 2–15), not ActionWnd panel ids.
/// Non-zero means <c>bHideRightHandMesh</c> / <c>bHideLeftHandMesh</c> while the social sequence plays;
/// <c>AnimEnd</c> clears both flags (Pawn.uc:3146–3147).
/// </summary>
public static class InterludeSocialWeaponHideCatalog
{
    struct HideRow
    {
        public readonly int WireId;
        public readonly bool HideRight;
        public readonly bool HideLeft;

        public HideRow(int wireId, bool hideRight, bool hideLeft)
        {
            WireId = wireId;
            HideRight = hideRight;
            HideLeft = hideLeft;
        }
    }

    /// <summary>Lossless excerpt from LineageWarrior.int (public Interlude fixture lineage-rust lineagewarrior.int.txt).</summary>
    static readonly HideRow[] PlayerRows =
    {
        new HideRow(2, true, false),  // Greeting
        new HideRow(3, false, false), // Victory
        new HideRow(4, false, false), // Advance
        new HideRow(5, true, true),  // No
        new HideRow(6, true, true),  // Yes
        new HideRow(7, true, true),  // Bow
        new HideRow(8, true, true),  // Unaware
        new HideRow(9, true, true),  // Social Waiting
        new HideRow(10, true, true), // Laugh
        new HideRow(11, true, true), // Applaud
        new HideRow(12, true, true), // Dance
        new HideRow(13, true, true), // Sorrow
        // 14 Charm / 15 Shyness+level-up: not set in the committed int excerpt → retail default 0 (visible).
    };

    /// <summary>
    /// Hide flags for a wire <c>SocialAction</c> on a player-class pawn. Returns false when both hands stay visible.
    /// Unknown wire ids log an error and return false.
    /// </summary>
    public static bool TryGetPlayerHideFlags(int wireSocialActionId, out bool hideRightHandMesh, out bool hideLeftHandMesh)
    {
        hideRightHandMesh = false;
        hideLeftHandMesh = false;

        for (int i = 0; i < PlayerRows.Length; i++)
        {
            if (PlayerRows[i].WireId != wireSocialActionId)
                continue;
            hideRightHandMesh = PlayerRows[i].HideRight;
            hideLeftHandMesh = PlayerRows[i].HideLeft;
            return hideRightHandMesh || hideLeftHandMesh;
        }

        if (wireSocialActionId is < 2 or > 15)
        {
            Debug.LogError(
                "[SocialWeaponHide] unknown wire SocialAction id=" + wireSocialActionId +
                " (PcSocialHide arrays are keyed by wire ids 2–15).");
            return false;
        }

        return false;
    }
}