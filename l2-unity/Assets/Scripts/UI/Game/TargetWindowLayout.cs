/// <summary>
/// Declarative visibility for one <see cref="TargetWindow"/> presentation frame.
/// </summary>
public struct TargetWindowLayout
{
    public bool ShowWindow;
    public bool ShowHealth;
    /// <summary>Retail shows barMP for self / own pet only; Fineage keeps it hidden until MP chrome exists.</summary>
    public bool ShowMana;
    public bool ShowRankName;
    public bool ShowPledge;
    public bool ShowAlliance;
    public bool ShowPledgeCrest;
    public bool ShowAllianceCrest;
    public bool ShowExpandButton;
    public bool ShowMobProperties;
    public bool ShowMobEffectIcons;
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
            return new TargetWindowLayout { ShowWindow = false };
        }

        bool isCharacter = kind == TargetKind.Self || kind == TargetKind.Player;
        bool isMobLike = kind == TargetKind.Mob || kind == TargetKind.Npc || kind == TargetKind.Summon;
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
            // The chevron is baked into the right cap for every target, so its hit area follows it.
            ShowExpandButton = true,
            ShowMobProperties = isMobLike && expanded && hasMobPropertyIcons,
            ShowMobEffectIcons = isMobLike && TargetWindow.CanShowTargetAbnormals(targetData),
        };
    }
}