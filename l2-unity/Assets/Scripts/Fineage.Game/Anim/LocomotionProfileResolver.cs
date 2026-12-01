// Resolves locomotion suffix from CombatStyleProfile + weapon types (Fineage.Game boundary).
public static class LocomotionProfileResolver
{
    public static LocomotionProfile ResolveFromCombatStyle(CombatStyleProfile combat, string entityLabel = null)
    {
        if (combat.IsResolved && !string.IsNullOrEmpty(combat.AnimSuffix))
            return new LocomotionProfile(combat.AnimSuffix, isResolved: true);

        FineageLog.Error(
            FineageLogCategory.World,
            "LocomotionProfile: unresolved CombatStyle" +
            (string.IsNullOrEmpty(entityLabel) ? "" : " entity=" + entityLabel));
        return LocomotionProfile.BareHand;
    }

    public static string RemoteAnimatorSuffix(CombatStyleProfile combat, string entityLabel = null) =>
        ResolveFromCombatStyle(combat, entityLabel).AnimSuffix;
}
