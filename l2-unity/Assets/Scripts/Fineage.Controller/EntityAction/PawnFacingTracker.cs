using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Death flag the facing tracker reads from a pawn. <see cref="Entity"/> implements it; the tracker lives in
/// Fineage.Controller and cannot see Entity.
/// </summary>
public interface IPawnLifeState
{
    bool IsPawnDead { get; }
}

/// <summary>
/// The one place that turns a pawn toward another pawn as part of an action (attack swing, bow/magic cast,
/// NPC dialog). Mobius <c>Creature.doAttack</c> / <c>doCast</c> call <c>setHeading(calculateHeadingFrom(this, target))</c>
/// only while the action starts; selecting a target never turns anybody (<c>Action</c> -> <c>setTarget</c>).
///
/// Every entry has an owner action and ends with it:
/// <list type="bullet">
/// <item><see cref="TurnOnce"/> — melee / non-bow physical skill: turn until aligned, then the entry removes itself.</item>
/// <item><see cref="BeginFollow"/> — bow and magic: keep facing until the action calls <see cref="End"/>.</item>
/// </list>
/// Both end when the actor or the target dies or leaves the scene, or when the local hero starts running
/// (one-shot only). Nothing here reads target selection.
/// </summary>
public sealed class PawnFacingTracker
{
    public const string EndTargetDead = "target-dead";
    public const string EndActorDead = "actor-dead";
    public const string EndGone = "actor-or-target-gone";
    public const string EndAligned = "aligned";
    public const string EndLocalMoving = "local-moving";

    struct Entry
    {
        public Transform Actor;
        public Transform Target;
        public IPawnLifeState ActorLife;
        public IPawnLifeState TargetLife;
        public int Rate;
        public bool OneShot;
    }

    readonly L2PawnYaw _yaw;
    readonly System.Func<Transform, IPawnLifeState> _lifeOf;
    readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>(8);
    readonly List<int> _ids = new List<int>(8);
    readonly List<KeyValuePair<int, string>> _ended = new List<KeyValuePair<int, string>>(8);

    /// <param name="lifeOf">Death flag of a pawn transform; defaults to the <see cref="IPawnLifeState"/> component (Entity).</param>
    public PawnFacingTracker(L2PawnYaw yaw, System.Func<Transform, IPawnLifeState> lifeOf = null)
    {
        _yaw = yaw ?? throw new System.ArgumentNullException(nameof(yaw));
        _lifeOf = lifeOf ?? (t => t.GetComponent<IPawnLifeState>());
    }

    public int ActiveCount => _entries.Count;

    public bool Has(int objectId) => _entries.ContainsKey(objectId);

    /// <summary>Keep <paramref name="actor"/> facing <paramref name="target"/> until <see cref="End"/> (bow shot, magic cast).</summary>
    public void BeginFollow(int objectId, Transform actor, Transform target, int headingUnitsPerSecond)
    {
        Add(objectId, actor, target, headingUnitsPerSecond, oneShot: false);
    }

    /// <summary>Turn <paramref name="actor"/> toward <paramref name="target"/> once (swing start); removed when aligned.</summary>
    public void TurnOnce(int objectId, Transform actor, Transform target, int headingUnitsPerSecond)
    {
        Add(objectId, actor, target, headingUnitsPerSecond, oneShot: true);
    }

    void Add(int objectId, Transform actor, Transform target, int rate, bool oneShot)
    {
        if (objectId == 0)
            throw new System.ArgumentException("PawnFacingTracker needs a non-zero object id", nameof(objectId));
        if (actor == null)
            throw new System.ArgumentNullException(nameof(actor), "facing actor missing for object " + objectId);
        if (target == null)
            throw new System.ArgumentNullException(nameof(target), "facing target missing for object " + objectId);

        // Mobius beginCast: "Make sure that char is facing selected target" — `if (target != this) setHeading(...)`
        // (Creature.java). Casting on yourself is a normal action (Sonic Focus, buffs, toggles), not a wrong target:
        // there is no other pawn to face, so the action owns no facing. A follow left by the previous action ends
        // here, because this action never turns the pawn.
        if (actor == target)
        {
            _entries.Remove(objectId);
            return;
        }

        _entries[objectId] = new Entry
        {
            Actor = actor,
            Target = target,
            ActorLife = _lifeOf(actor),
            TargetLife = _lifeOf(target),
            Rate = rate > 0 ? rate : L2PawnYaw.RotationRateYaw,
            OneShot = oneShot,
        };
    }

    /// <summary>The owner action finished, was cancelled or was refused. No-op when nothing is registered.</summary>
    public bool End(int objectId)
    {
        return _entries.Remove(objectId);
    }

    public void Clear()
    {
        _entries.Clear();
    }

    /// <summary>
    /// One facing step for every entry. <paramref name="localObjectId"/> is the hero: while he runs, the move path
    /// owns his yaw, so his one-shot turns are dropped and his follows wait. Ended entries are reported to
    /// <paramref name="ended"/> (object id, reason) so the caller can log them.
    /// </summary>
    public void Step(float deltaTime, int localObjectId, bool localMoving, List<KeyValuePair<int, string>> ended = null)
    {
        if (_entries.Count == 0)
            return;

        _ids.Clear();
        foreach (int id in _entries.Keys)
            _ids.Add(id);
        _ended.Clear();

        for (int i = 0; i < _ids.Count; i++)
        {
            int id = _ids[i];
            Entry entry = _entries[id];

            string reason = EndReason(entry);
            if (reason == null && id == localObjectId && localMoving)
            {
                if (entry.OneShot)
                    reason = EndLocalMoving;
                else
                    continue;
            }

            if (reason == null && StepYaw(entry, deltaTime))
                reason = EndAligned;

            if (reason != null)
            {
                _entries.Remove(id);
                _ended.Add(new KeyValuePair<int, string>(id, reason));
            }
        }

        if (ended != null)
            ended.AddRange(_ended);
    }

    static string EndReason(Entry entry)
    {
        if (entry.Actor == null || entry.Target == null)
            return EndGone;
        if (entry.ActorLife != null && entry.ActorLife.IsPawnDead)
            return EndActorDead;
        if (entry.TargetLife != null && entry.TargetLife.IsPawnDead)
            return EndTargetDead;
        return null;
    }

    /// <summary>Returns true when a one-shot entry reached its heading and can go.</summary>
    bool StepYaw(Entry entry, float deltaTime)
    {
        Transform actor = entry.Actor;
        Vector3 dir = entry.Target.position - actor.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return entry.OneShot;

        L2PawnYawDrive drive = actor.GetComponent<L2PawnYawDrive>();
        if (drive != null)
            drive.Stop();

        float desired = Quaternion.LookRotation(dir).eulerAngles.y;
        float current = actor.eulerAngles.y;
        float maxStep = _yaw.DegreesPerSecond(entry.Rate) * deltaTime;
        float next = _yaw.StepDegrees(current, desired, maxStep);
        actor.rotation = Quaternion.Euler(0f, next, 0f);
        return entry.OneShot && Mathf.Abs(Mathf.DeltaAngle(next, desired)) <= L2PawnYaw.ArriveDeg;
    }
}
