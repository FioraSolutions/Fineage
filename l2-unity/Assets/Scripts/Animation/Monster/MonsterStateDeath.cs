
using UnityEngine;

public partial class MonsterStateDeath : MonsterStateBase
{
    static IAnimationManager Animations(Animator animator) =>
        BaseAnimationController.TryResolveAnimationManager(animator, out IAnimationManager manager)
            ? manager
            : null;
    public const float HoldNorm = 0.999f;
    /// <summary>Normalized time from which the death clip is frozen on its last frame.</summary>
    public const float HoldFrom = 0.97f;

    bool _loggedStale;
    bool _holdTraced;

    public string parameterName;






}
