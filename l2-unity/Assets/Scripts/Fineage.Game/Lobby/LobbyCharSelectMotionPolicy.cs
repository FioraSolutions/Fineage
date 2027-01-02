using UnityEngine;

/// <summary>
/// Retail Interlude character-select pawn motion (lobby <c>LineagePawn</c>, <c>bLobbyCharacter</c>).
/// At the slot: weapon-specific <c>wait_*</c> (Mobius AnimTween + equipped weapon).
/// Choosing another character: <c>walk_*</c> to the spotlight, previous selection walks back to its slot, then <c>wait_*</c>.
/// Clicking the already selected standing pawn: one-shot <c>Social_victory</c> (wire SocialAction id 3; ActionWnd panel 13).
/// Entering the world does not play additional lobby locomotion on the client — zone spawn handles the hero.
/// </summary>
public static class LobbyCharSelectMotionPolicy
{
    /// <summary>Mobius CT0 Interlude wire id for Victory (maps to <c>Social_victory</c> clip stem).</summary>
    public const int VictoryWireSocialActionId = 3;

    /// <summary>Matches <see cref="AnimationNames.WAIT"/> — AnimationManager appends the weapon token.</summary>
    public const string WaitLocomotionPrefix = "wait_";

    /// <summary>Matches <see cref="AnimationNames.WALK"/> — AnimationManager appends the weapon token.</summary>
    public const string WalkLocomotionPrefix = "walk_";

    public static bool ShouldPlayVictoryOnPawnClick(bool clickedSlotIsAlreadySelected, bool pawnIsWalking) =>
        clickedSlotIsAlreadySelected && !pawnIsWalking;

    public static bool ShouldChangeSelectionOnPawnClick(bool clickedSlotIsAlreadySelected) =>
        !clickedSlotIsAlreadySelected;

    public static bool TryGetVictoryClipStem(out string clipStem) =>
        InterludeSocialAnimationCatalog.TryGetClipStem(VictoryWireSocialActionId, out clipStem);

    public static bool TryLoadVictoryClip(CharacterRaceAnimation race, out AnimationClip clip)
    {
        clip = null;
        if (!TryGetVictoryClipStem(out string stem))
            return false;
        return InterludeSocialAnimationCatalog.TryLoadClip(race, stem, out clip);
    }
}