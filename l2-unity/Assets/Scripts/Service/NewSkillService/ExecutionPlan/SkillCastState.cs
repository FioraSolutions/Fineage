/// <summary>Lifecycle states of <see cref="SkillCastSession"/>.</summary>
public enum SkillCastState
{
    Created = 0,
    Casting = 1,
    Released = 2,
    InFlight = 3,
    AwaitingImpact = 4,
    Completed = 5,
    Canceled = 6,
    Faulted = 7,
}