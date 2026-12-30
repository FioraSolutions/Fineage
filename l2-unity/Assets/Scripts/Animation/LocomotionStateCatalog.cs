using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Precomputed Animator short-name hashes for locomotion gait states (walk/run and weapon-specific player gaits).
/// Used by movement reconciliation without scanning or substring-matching live state names.
/// </summary>
public static class LocomotionStateCatalog
{
    public static readonly int CreatureWalkHash = Animator.StringToHash("walk");
    public static readonly int CreatureRunHash = Animator.StringToHash("run");

    static readonly HashSet<int> CreatureGaitHashes = new HashSet<int>
    {
        CreatureWalkHash,
        CreatureRunHash,
    };

    static readonly Dictionary<string, HashSet<int>> PlayerGaitHashesBySuffix =
        new Dictionary<string, HashSet<int>>(System.StringComparer.Ordinal);

    public static readonly string[] PlayerLocomotionSuffixes =
    {
        "hand", "1HS", "2HS", "dual", "pole", "bow",
    };

    static LocomotionStateCatalog()
    {
        for (int i = 0; i < PlayerLocomotionSuffixes.Length; i++)
        {
            string suffix = PlayerLocomotionSuffixes[i];
            var set = new HashSet<int>
            {
                Animator.StringToHash("walk_" + suffix),
                Animator.StringToHash("run_" + suffix),
            };
            PlayerGaitHashesBySuffix[suffix] = set;
        }
    }

    public static bool IsCreatureLocomotionGait(int shortNameHash) =>
        CreatureGaitHashes.Contains(shortNameHash);

    public static bool IsPlayerLocomotionGait(int shortNameHash, string animSuffix)
    {
        if (string.IsNullOrEmpty(animSuffix))
            animSuffix = LocomotionProfile.BareHand.AnimSuffix;
        return PlayerGaitHashesBySuffix.TryGetValue(animSuffix, out HashSet<int> set) &&
               set.Contains(shortNameHash);
    }

    public static bool IsLocomotionGaitForEntity(Entity entity, int shortNameHash)
    {
        if (shortNameHash == 0)
            return false;

        if (entity is MonsterEntity || entity is NpcEntity)
            return IsCreatureLocomotionGait(shortNameHash);

        if (entity is UserEntity || entity is PlayerEntity)
        {
            string suffix = ResolvePlayerSuffix(entity);
            return IsPlayerLocomotionGait(shortNameHash, suffix);
        }

        return IsCreatureLocomotionGait(shortNameHash);
    }

    public static bool StateIsLocomotionGait(Entity entity, AnimatorStateInfo state) =>
        state.fullPathHash != 0 && IsLocomotionGaitForEntity(entity, state.shortNameHash);

    static string ResolvePlayerSuffix(Entity entity)
    {
        if (entity?.Gear != null && entity.Gear.CombatStyle.IsResolved)
            return entity.Gear.CombatStyle.AnimSuffix;
        return LocomotionProfile.BareHand.AnimSuffix;
    }
}