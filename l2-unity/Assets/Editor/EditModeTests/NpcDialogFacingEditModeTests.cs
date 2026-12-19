using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2550: NPC dialog facing is a single server heading turn, not continuous tracking of the local player.
/// </summary>
public sealed class NpcDialogFacingEditModeTests
{
    const int NpcId = 4242;
    const int HeroId = 9001;

    sealed class FakeLife : IPawnLifeState
    {
        public bool IsPawnDead => false;
    }

    readonly List<GameObject> _spawned = new List<GameObject>();
    CombatFacingService _facing;
    CombatFacingService _previousFacing;
    PlayerEntity _previousLocal;
    GameObject _facingGo;

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        _previousFacing = CombatPacketServices.Facing;
        _previousLocal = DomainPacketServices.LocalPlayer;

        _facingGo = new GameObject("NpcDialogFacingTestFacing");
        _facing = _facingGo.AddComponent<CombatFacingService>();
        typeof(CombatFacingService).GetField("_pawnYaw", InstanceNonPublic)
            ?.SetValue(_facing, new L2PawnYaw());
        CombatPacketServices.Bind(facing: _facing);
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
        CombatPacketServices.Bind(facing: _previousFacing);
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        if (_facingGo != null)
            Object.DestroyImmediate(_facingGo);
    }

    Transform SpawnNpc(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        var npc = go.AddComponent<NpcEntity>();
        npc.Identity = new EntityIdentity { Id = NpcId };
        _spawned.Add(go);
        return go.transform;
    }

    Transform SpawnHero(Vector3 position)
    {
        var go = new GameObject("hero");
        go.transform.position = position;
        var hero = go.AddComponent<PlayerEntity>();
        hero.Identity = new EntityIdentity { Id = HeroId };
        _spawned.Add(go);
        DomainPacketServices.Bind(localPlayer: hero);
        return go.transform;
    }

    static float Yaw(Transform t) => t.eulerAngles.y;

    void StepFacing(float deltaSeconds)
    {
        var tracker = (PawnFacingTracker)typeof(CombatFacingService)
            .GetField("_tracker", InstanceNonPublic)
            ?.GetValue(_facing);
        Assert.NotNull(tracker, "CombatFacingService must build PawnFacingTracker after BeginFollow");
        int localId = DomainPacketServices.LocalPlayer?.Identity?.Id ?? 0;
        tracker.Step(deltaSeconds, localId, localMoving: false);
    }

    [Test]
    public void BeginFollow_on_npc_tracks_a_moving_player()
    {
        Transform npc = SpawnNpc("merchant", Vector3.zero);
        Transform hero = SpawnHero(new Vector3(5f, 0f, 0f));

        _facing.BeginFollow(NpcId, npc, hero, L2PawnYaw.RotationRateYaw);
        StepFacing(1f);
        Assert.AreEqual(90f, Yaw(npc), 0.1f, "follow must turn the NPC toward the player before they move");

        float yawFacingEast = Yaw(npc);
        hero.position = new Vector3(0f, 0f, 5f);
        StepFacing(1f);

        Assert.That(
            Mathf.Abs(Mathf.DeltaAngle(yawFacingEast, Yaw(npc))),
            Is.GreaterThan(0.5f),
            "continuous follow must rotate the NPC when the player moves (the regression we guard against)");
    }

    [Test]
    public void Dialog_open_clears_begin_follow_on_the_npc()
    {
        Transform npc = SpawnNpc("merchant", Vector3.zero);
        Transform hero = SpawnHero(new Vector3(5f, 0f, 0f));

        _facing.BeginFollow(NpcId, npc, hero, L2PawnYaw.RotationRateYaw);
        Assert.IsTrue(_facing.HasFollow(NpcId));

        NpcDialogClientFacing.OnDialogOpened(NpcId);

        Assert.IsFalse(_facing.HasFollow(NpcId), "opening dialog must end client follow glue on the NPC");

        float yawAfterOpen = Yaw(npc);
        hero.position = new Vector3(0f, 0f, 8f);
        for (int i = 0; i < 4; i++)
            StepFacing(1f);

        Assert.AreEqual(yawAfterOpen, Yaw(npc), 0.5f,
            "after dialog opens the NPC must not keep tracking the local player");
    }

    [Test]
    public void Server_heading_snap_on_npc_is_one_shot_and_clears_follow()
    {
        Transform npc = SpawnNpc("merchant", Vector3.zero);
        Transform hero = SpawnHero(new Vector3(5f, 0f, 0f));

        _facing.BeginFollow(NpcId, npc, hero, L2PawnYaw.RotationRateYaw);

        const int heading = 16_384;
        EntityWorldApply.SnapTransform(npc.GetComponent<NpcEntity>(), npc.position, heading);

        Assert.IsFalse(_facing.HasFollow(NpcId), "server StopRotation must drop client follow on the NPC");

        float yawAfterSnap = Yaw(npc);
        hero.position = new Vector3(-6f, 0f, 2f);
        for (int i = 0; i < 4; i++)
            StepFacing(1f);

        Assert.AreEqual(yawAfterSnap, Yaw(npc), 0.5f,
            "a server heading correction must not turn into continuous tracking");
    }
}