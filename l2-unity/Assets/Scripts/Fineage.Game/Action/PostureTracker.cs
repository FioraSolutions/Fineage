using System.Collections.Generic;

/// <summary>Server-confirmed posture (last <c>ChangeWaitType</c> sitting/standing).</summary>
public enum PostureLogical
{
    Standing = 0,
    Sitting = 1,
}

/// <summary>The visual transition still playing toward <see cref="PostureLogical"/>.</summary>
public enum PostureTransition
{
    None = 0,
    SittingDown = 1,
    StandingUp = 2,
}

/// <summary>
/// One posture store for every pawn (local hero and remote players alike), keyed by object id.
/// Logical posture comes only from the zone's <c>ChangeWaitType</c> (no local prediction); the visual transition
/// (sit-down / stand-up clip) is tracked separately with a generation counter so a stale clip-end callback from an
/// older transition can never override a newer state. Movement and death interrupt the transition.
/// </summary>
public static class PostureTracker
{
    struct Row
    {
        public PostureLogical Logical;
        public PostureTransition Transition;
        public int Generation;
    }

    static readonly Dictionary<int, Row> Rows = new Dictionary<int, Row>();

    public static PostureLogical LogicalOf(int objectId) =>
        Rows.TryGetValue(objectId, out Row r) ? r.Logical : PostureLogical.Standing;

    public static PostureTransition TransitionOf(int objectId) =>
        Rows.TryGetValue(objectId, out Row r) ? r.Transition : PostureTransition.None;

    public static int GenerationOf(int objectId) =>
        Rows.TryGetValue(objectId, out Row r) ? r.Generation : 0;

    /// <summary>
    /// The seat pose is held while logically seated and while the stand-up clip is still playing, so a locomotion
    /// wait/run CrossFade cannot cut the stand-up short.
    /// </summary>
    public static bool HoldsSeatPose(int objectId)
    {
        if (objectId <= 0 || !Rows.TryGetValue(objectId, out Row r))
            return false;
        return r.Logical == PostureLogical.Sitting || r.Transition == PostureTransition.StandingUp;
    }

    /// <summary>Zone <c>ChangeWaitType</c> WT_SITTING / WT_STANDING. Returns the new transition generation.</summary>
    public static int ApplyServer(int objectId, bool sitting)
    {
        Rows.TryGetValue(objectId, out Row r);
        r.Logical = sitting ? PostureLogical.Sitting : PostureLogical.Standing;
        r.Transition = sitting ? PostureTransition.SittingDown : PostureTransition.StandingUp;
        r.Generation++;
        Rows[objectId] = r;
        return r.Generation;
    }

    /// <summary>
    /// Clip-end callback for the transition started at <paramref name="generation"/>. False (and no change) when a
    /// newer transition or an interrupt superseded it, or nothing is in flight.
    /// </summary>
    public static bool TryCompleteTransition(int objectId, int generation, out PostureTransition completed)
    {
        completed = PostureTransition.None;
        if (!Rows.TryGetValue(objectId, out Row r) || r.Generation != generation || r.Transition == PostureTransition.None)
            return false;
        completed = r.Transition;
        r.Transition = PostureTransition.None;
        Rows[objectId] = r;
        return true;
    }

    /// <summary>Movement / death / revive: the pawn is standing now, any running clip-end is stale.</summary>
    public static void Interrupt(int objectId)
    {
        if (objectId <= 0 || !Rows.TryGetValue(objectId, out Row r))
            return;
        r.Logical = PostureLogical.Standing;
        r.Transition = PostureTransition.None;
        r.Generation++;
        Rows[objectId] = r;
    }

    public static void ClearAll() => Rows.Clear();
}
