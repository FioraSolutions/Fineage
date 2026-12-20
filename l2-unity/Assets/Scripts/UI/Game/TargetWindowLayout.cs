/// <summary>
/// Declarative visibility for one <see cref="TargetWindow"/> presentation frame.
/// </summary>
public readonly struct TargetWindowLayout
{
    public bool ShowWindow { get; init; }
    public bool ShowHealth { get; init; }
    /// <summary>Retail shows barMP for self / own pet only; Fineage keeps it hidden until MP chrome exists.</summary>
    public bool ShowMana { get; init; }
    public bool ShowRankName { get; init; }
    public bool ShowPledge { get; init; }
    public bool ShowAlliance { get; init; }
    public bool ShowPledgeCrest { get; init; }
    public bool ShowAllianceCrest { get; init; }
    public bool ShowExpandButton { get; init; }
    public bool ShowMobProperties { get; init; }
    public bool ShowMobEffectIcons { get; init; }
}

public static class TargetWindowLayoutResolver
{
    public static TargetWindowLayout Resolve(
        TargetKind kind,
        TargetData targetData,
        bool expanded,
        bool hasMobPropertyIcons)
    {
        if (kind == TargetKind.None)
        {
            return new TargetWindowLayout
            {
                ShowWindow = false,
            };
        }

        bool isCharacter = kind == TargetKind.Self || kind == TargetKind.Player;
        bool isMobLike = kind == TargetKind.Mob || kind == TargetKind.Npc;
        bool pledgeBlock = isCharacter && expanded;

        return new TargetWindowLayout
        {
            ShowWindow = true,
            ShowHealth = targetData != null && !TargetWindow.ShouldHideHpBar(targetData),
            ShowMana = false,
            ShowRankName = false,
            ShowPledge = pledgeBlock,
            ShowAlliance = pledgeBlock,
            // Crest pipeline not wired; keep hidden even when pledge text shows (retail uses crest + offset names).
            ShowPledgeCrest = false,
            ShowAllianceCrest = false,
            ShowExpandButton = isCharacter || (isMobLike && hasMobPropertyIcons),
            ShowMobProperties = isMobLike && expanded && hasMobPropertyIcons,
            ShowMobEffectIcons = isMobLike && TargetWindow.CanShowTargetAbnormals(targetData),
        };
    }
}