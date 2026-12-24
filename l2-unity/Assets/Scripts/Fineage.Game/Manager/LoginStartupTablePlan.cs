using System.Collections.Generic;

/// <summary>
/// Declarative split between login/account-lobby work and deferred world caches (#2762).
/// <see cref="TableInitializer"/> chunk ids must stay in sync with these sets.
/// </summary>
public static class LoginStartupTablePlan
{
    public static readonly IReadOnlyCollection<string> AccountLobbyStepIds = new[]
    {
        "items.Initialize",
        "itemNames.Initialize",
        "logonGrps.Initialize",
        "models.InitializeCharacterSpawnTables",
        "actionNames.Initialize",
        "animLengths.Initialize",
        "icons.Initialize",
        "icons.CacheInterfaceIcons",
        "skillAnimDatabase.Initialize",
    };

    public static readonly IReadOnlyCollection<string> WorldStepIds = new[]
    {
        "armorGrps.Initialize",
        "etcItemGrps.Initialize",
        "weaponGrps.Initialize",
        "items.CacheItems",
        "npcDecoEffects.Initialize",
        "npcGrps.Initialize",
        "questNames.Initialize",
        "recipes.Initialize",
        "npcNames.Initialize",
        "skillNames.Initialize",
        "skillGrps.Initialize",
        "mobSkillAnimGrps.Initialize",
        "animTweens.Initialize",
        "skillAnimDatabase.InitializeSpAtkCatalog",
        "enterEvents.Initialize",
        "models.InitializeWorldAssetCaches",
        "icons.CacheIcons",
        "icons.CacheOtherIcons",
    };

    public static bool IsWorldDeferredStep(string stepId) => Contains(WorldStepIds, stepId);

    public static bool IsAccountLobbyStep(string stepId) => Contains(AccountLobbyStepIds, stepId);

    static bool Contains(IReadOnlyCollection<string> set, string stepId)
    {
        foreach (string id in set)
        {
            if (id == stepId)
                return true;
        }

        return false;
    }
}