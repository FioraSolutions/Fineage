
using UnityEngine;

public partial class MonsterStateDeath : MonsterStateBase
{

    static IAnimationManager Animations => AnimationPacketServices.Animations;
    public const float HoldNorm = 0.999f;
    /// <summary>Normalized time from which the death clip is frozen on its last frame.</summary>
    public const float HoldFrom = 0.97f;

    // Set around our own Play(HoldNorm): that re-enters the state (Exit then Enter) and must not undo the hold.
    bool _holdReentry;
    bool _loggedStale;
    bool _holdTraced;
    int _holdFrame;
    bool InHoldReentry => _holdReentry && Time.frameCount - _holdFrame <= 1;

    public string parameterName;






}
