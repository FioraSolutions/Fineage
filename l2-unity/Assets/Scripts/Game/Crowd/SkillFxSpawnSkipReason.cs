/// <summary>Why a non-priority skill FX spawn was skipped (#2975).</summary>
public enum SkillFxSpawnSkipReason
{
    None = 0,
    DrawVisibility = 1,
    BudgetTier2 = 2,
    BudgetTier3 = 3,
}