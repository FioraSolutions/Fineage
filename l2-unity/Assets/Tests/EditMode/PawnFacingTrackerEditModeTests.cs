using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2067: a pawn turns toward a pawn only as part of an action (swing, bow / magic cast, dialog) and only while the
/// action lives. Selecting a target registers nothing, so nothing turns; death, cancel and despawn end the turn.
/// </summary>
public class PawnFacingTrackerEditModeTests
{
    sealed class FakeLife : IPawnLifeState
    {
        public bool Dead;
        public bool IsPawnDead => Dead;
    }

    const int HeroId = 100;
    const int MobId = 200;

    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly Dictionary<Transform, FakeLife> _life = new Dictionary<Transform, FakeLife>();
    PawnFacingTracker _tracker;

    [SetUp]
    public void SetUp()
    {
        _tracker = new PawnFacingTracker(new L2PawnYaw(), t => _life[t]);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Object.DestroyImmediate(_spawned[i]);
        }

        _spawned.Clear();
        _life.Clear();
    }

    Transform Spawn(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        _spawned.Add(go);
        _life[go.transform] = new FakeLife();
        return go.transform;
    }

    static float Yaw(Transform t) => t.eulerAngles.y;

    void Kill(Transform t) => _life[t].Dead = true;

    [Test]
    public void Selecting_a_target_registers_no_facing_and_rotates_nobody()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Spawn("mob", new Vector3(5f, 0f, 0f));
        float before = Yaw(hero);

        _tracker.Step(1f, HeroId, false);

        Assert.AreEqual(0, _tracker.ActiveCount);
        Assert.AreEqual(before, Yaw(hero), 0.001f);
    }

    [Test]
    public void TurnOnce_faces_the_target_then_removes_itself()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));

        _tracker.TurnOnce(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);
        Assert.IsTrue(_tracker.Has(HeroId));
        _tracker.Step(1f, HeroId, false);

        Assert.AreEqual(90f, Yaw(hero), 0.1f);
        Assert.IsFalse(_tracker.Has(HeroId), "a melee turn must end when aligned");

        mob.position = new Vector3(0f, 0f, -5f);
        _tracker.Step(1f, HeroId, false);
        Assert.AreEqual(90f, Yaw(hero), 0.1f, "an ended turn must not follow the mob any more");
    }

    [Test]
    public void TurnOnce_stops_when_the_target_dies_mid_turn()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));

        _tracker.TurnOnce(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);
        _tracker.Step(0.1f, HeroId, false);
        float partway = Yaw(hero);
        Assert.Greater(partway, 1f);
        Assert.Less(partway, 89f);

        Kill(mob);
        var ended = new List<KeyValuePair<int, string>>();
        _tracker.Step(1f, HeroId, false, ended);

        Assert.AreEqual(partway, Yaw(hero), 0.001f);
        Assert.IsFalse(_tracker.Has(HeroId));
        Assert.AreEqual(1, ended.Count);
        Assert.AreEqual(PawnFacingTracker.EndTargetDead, ended[0].Value);
    }

    [Test]
    public void Follow_tracks_a_moving_target_until_the_action_ends_it()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));

        _tracker.BeginFollow(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);
        _tracker.Step(1f, HeroId, false);
        Assert.AreEqual(90f, Yaw(hero), 0.1f);
        Assert.IsTrue(_tracker.Has(HeroId), "a bow / magic follow stays until its action ends it");

        mob.position = new Vector3(0f, 0f, 5f);
        _tracker.Step(1f, HeroId, false);
        Assert.AreEqual(0f, Mathf.DeltaAngle(Yaw(hero), 0f), 0.1f);

        Assert.IsTrue(_tracker.End(HeroId), "shot / cast end / cancel / reject ends the follow");
        mob.position = new Vector3(-5f, 0f, 0f);
        _tracker.Step(1f, HeroId, false);
        Assert.AreEqual(0f, Mathf.DeltaAngle(Yaw(hero), 0f), 0.1f);
    }

    [Test]
    public void Follow_ends_when_the_target_dies()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));
        _tracker.BeginFollow(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);
        _tracker.Step(1f, HeroId, false);

        Kill(mob);
        mob.position = new Vector3(0f, 0f, 5f);
        var ended = new List<KeyValuePair<int, string>>();
        _tracker.Step(1f, HeroId, false, ended);

        Assert.AreEqual(90f, Yaw(hero), 0.1f, "a corpse must not turn the hero");
        Assert.IsFalse(_tracker.Has(HeroId));
        Assert.AreEqual(PawnFacingTracker.EndTargetDead, ended[0].Value);
    }

    [Test]
    public void Follow_ends_when_the_actor_dies()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));
        _tracker.BeginFollow(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);

        Kill(hero);
        var ended = new List<KeyValuePair<int, string>>();
        _tracker.Step(1f, HeroId, false, ended);

        Assert.AreEqual(0f, Yaw(hero), 0.001f);
        Assert.AreEqual(PawnFacingTracker.EndActorDead, ended[0].Value);
    }

    [Test]
    public void Follow_ends_when_the_target_is_despawned()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));
        _tracker.BeginFollow(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);

        Object.DestroyImmediate(mob.gameObject);
        var ended = new List<KeyValuePair<int, string>>();
        _tracker.Step(1f, HeroId, false, ended);

        Assert.AreEqual(0f, Yaw(hero), 0.001f);
        Assert.IsFalse(_tracker.Has(HeroId));
        Assert.AreEqual(PawnFacingTracker.EndGone, ended[0].Value);
    }

    [Test]
    public void Running_hero_owns_his_yaw_so_a_pending_swing_turn_is_dropped_not_deferred()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));
        _tracker.TurnOnce(HeroId, hero, mob, L2PawnYaw.RotationRateYaw);

        var ended = new List<KeyValuePair<int, string>>();
        _tracker.Step(1f, HeroId, true, ended);
        Assert.AreEqual(0f, Yaw(hero), 0.001f);
        Assert.AreEqual(PawnFacingTracker.EndLocalMoving, ended[0].Value);

        // Once he stops, nothing is left to turn him toward a stale target.
        _tracker.Step(1f, HeroId, false);
        Assert.AreEqual(0f, Yaw(hero), 0.001f);
    }

    [Test]
    public void Running_hero_keeps_a_cast_follow_but_does_not_rotate_while_the_move_path_owns_yaw()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));
        _tracker.BeginFollow(HeroId, hero, mob, L2PawnYaw.MagicRotationRateYaw);

        _tracker.Step(1f, HeroId, true);
        Assert.AreEqual(0f, Yaw(hero), 0.001f);
        Assert.IsTrue(_tracker.Has(HeroId));
    }

    [Test]
    public void Other_pawns_are_not_affected_by_the_heros_running_flag()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform npc = Spawn("npc", new Vector3(10f, 0f, 10f));
        Transform mob = Spawn("mob", new Vector3(20f, 0f, 10f));
        _tracker.TurnOnce(MobId, npc, mob, L2PawnYaw.RotationRateYaw);

        _tracker.Step(1f, HeroId, true);

        Assert.AreEqual(90f, Yaw(npc), 0.1f);
        Assert.AreEqual(0f, Yaw(hero), 0.001f);
    }

    [Test]
    public void Missing_target_or_object_id_throws_with_the_id_in_the_message()
    {
        Transform hero = Spawn("hero", Vector3.zero);

        var noTarget = Assert.Throws<System.ArgumentNullException>(
            () => _tracker.TurnOnce(HeroId, hero, null, L2PawnYaw.RotationRateYaw));
        StringAssert.Contains(HeroId.ToString(), noTarget.Message);
        Assert.Throws<System.ArgumentException>(
            () => _tracker.BeginFollow(0, hero, Spawn("mob", Vector3.one), L2PawnYaw.RotationRateYaw));
        Assert.AreEqual(0, _tracker.ActiveCount);
    }

    /// <summary>
    /// Mobius beginCast: <c>if (target != this) setHeading(calculateHeadingFrom(this, target))</c>. A player casting
    /// on himself (Sonic Focus, a buff, a toggle) has nobody to face, so the action owns no facing instead of
    /// failing the cast. The exception used to escape <c>NewPhysicalSkillsIntention.Enter</c> before
    /// <c>IfUseSelf</c>, which dropped the whole self-cast: no state change, no animation, no VFX.
    /// </summary>
    [Test]
    public void Casting_on_yourself_registers_no_facing_and_does_not_throw()
    {
        Transform hero = Spawn("hero", Vector3.zero);

        _tracker.TurnOnce(HeroId, hero, hero, L2PawnYaw.RotationRateYaw);
        Assert.AreEqual(0, _tracker.ActiveCount, "a self cast has no other pawn to face");

        _tracker.BeginFollow(HeroId, hero, hero, L2PawnYaw.MagicRotationRateYaw);
        Assert.AreEqual(0, _tracker.ActiveCount);
        Assert.AreEqual(0f, Yaw(hero), 0.001f);
    }

    [Test]
    public void Casting_on_yourself_ends_the_follow_left_by_the_previous_action()
    {
        Transform hero = Spawn("hero", Vector3.zero);
        Transform mob = Spawn("mob", new Vector3(5f, 0f, 0f));

        _tracker.BeginFollow(HeroId, hero, mob, L2PawnYaw.MagicRotationRateYaw);
        Assert.IsTrue(_tracker.Has(HeroId));

        // The next cast targets the hero himself: nobody owns his yaw from here on.
        _tracker.TurnOnce(HeroId, hero, hero, L2PawnYaw.RotationRateYaw);
        Assert.IsFalse(_tracker.Has(HeroId));

        mob.position = new Vector3(0f, 0f, -5f);
        _tracker.Step(1f, HeroId, false);
        Assert.AreEqual(0f, Yaw(hero), 0.001f, "a self cast must not keep turning the hero");
    }
}
