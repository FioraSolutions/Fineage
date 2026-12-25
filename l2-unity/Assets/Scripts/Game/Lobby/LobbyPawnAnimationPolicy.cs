using UnityEngine;

/// <summary>
/// Lobby / character-create gallery pawns only need wait locomotion; skill override clips load on demand.
/// </summary>
public static class LobbyPawnAnimationPolicy
{
    /// <summary>
    /// World pawns preload the per-race skill clip cache during <see cref="BaseAnimationController.Initialize"/>.
    /// Lobby presentation pawns (character select / create) skip that synchronous load.
    /// </summary>
    public static bool IsLobbyPresentationPawn(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return false;
        if (pawnRoot.GetComponent<SelectableCharacterEntity>() == null)
            return false;
        return pawnRoot.GetComponentInParent<Entity>(true) == null;
    }

    public static bool ShouldPreloadRaceSkillAnimations(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return true;
        if (!IsLobbyPresentationPawn(pawnRoot))
            return true;
        return false;
    }
}