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
    public static bool ShouldPreloadRaceSkillAnimations(GameObject pawnRoot)
    {
        if (pawnRoot == null)
            return true;
        if (pawnRoot.GetComponent<SelectableCharacterEntity>() == null)
            return true;
        return pawnRoot.GetComponentInParent<Entity>(true) != null;
    }
}