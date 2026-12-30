/// <summary>Why a pawn is in <see cref="CrowdDetailTier.TCulled"/> (draw hidden). Used to separate clip/cap/frustum from sound policy (#2971).</summary>
public enum VisibilityCullReason
{
    None = 0,
    Distance = 1,
    CharacterCap = 2,
    Camera = 3,
}