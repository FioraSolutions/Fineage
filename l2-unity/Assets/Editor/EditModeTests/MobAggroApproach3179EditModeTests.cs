using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// #3179: aggro chase must interpolate on the client; AttackState must not cancel it and
/// hard-snap the creature to the server's melee cell while the wire still leads the visual.
/// </summary>
public sealed class MobAggroApproach3179EditModeTests
{
    const int MobId = 317_920;
    const int PlayerId = 317_921;
    const string MonsterBasicController =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static readonly FieldInfo ControllerMovesField = typeof(ControllerPacketServices).GetField(
        "_moves",
        BindingFlags.Static | BindingFlags.NonPublic);

    GameObject _worldGo;
    World _world;
    WorldEntityRegistry<Entity> _entities;
    EntityActionMachine _actions;
    LiveMoves _moves;
    object _savedMoves;
    PlayerEntity _player;
    MonsterEntity _mob;
    readonly List<GameObject> _created = new List<GameObject>();

    sealed class LiveMoves : IMoveAllCharacters
    {
        readonly Dictionary<int, MovementData> _live = new Dictionary<int, MovementData>();

        public void AddMoveData(int id, MovementData data) => _live[id] = data;

        public void CancelMove(int objId) => _live.Remove(objId);

        public MovementData GetMove(int objId) => _live.TryGetValue(objId, out MovementData data) ? data : null;

        public bool IsMoving(int objId) => _live.ContainsKey(objId);

        public void Forget(int objId) => _live.Remove(objId);

        public void ReplayUserGait(int objId) { }

        public int LiveCount => _live.Count;
    }

    [SetUp]
    public void SetUp()
    {
        _savedMoves = ControllerMovesField.GetValue(null);
        ControllerPacketServices.EditorClearMovesBinding();
        _moves = new LiveMoves();
        ControllerMovesField.SetValue(null, _moves);

        _entities = new WorldEntityRegistry<Entity>();
        _worldGo = Track(new GameObject("world-aggro-3179"));
        _world = _worldGo.AddComponent<World>();
        typeof(World).GetField("_entities", Inst).SetValue(_world, _entities);

        _actions = new EntityActionMachine(new L2PawnRange(), new L2PawnYaw(), null, null, null);
        EntityActionPacketServices.Bind(actions: _actions);
        ControllerPacketServices.Bind(gameWorld: _world);

        _player = RegisterPlayer(new Vector3(12f, 0f, 0f));
        _mob = RegisterMob(new Vector3(0f, 0f, 0f));
    }

    [TearDown]
    public void TearDown()
    {
        EntityActionPacketServices.Bind(actions: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        ControllerPacketServices.EditorClearMovesBinding();
        ControllerMovesField.SetValue(null, _savedMoves);
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
    }

    GameObject Track(GameObject go)
    {
        _created.Add(go);
        return go;
    }

    PlayerEntity RegisterPlayer(Vector3 at)
    {
        var go = Track(new GameObject("player"));
        go.transform.position = at;
        var player = go.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = PlayerId };
        _entities.RegisterNpc(PlayerId, player);
        return player;
    }

    MonsterEntity RegisterMob(Vector3 at)
    {
        var go = Track(new GameObject("mob"));
        go.transform.position = at;
        var mob = go.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity
        {
            Id = MobId,
            Name = "Elpy",
            EntityType = EntityType.Monster,
            IsRunning = true,
        };
        mob.Stats = new Stats();
        mob.Stats.RunRealSpeed = 120f;
        mob.Stats.WalkRealSpeed = 40f;
        mob.UpdateNpcRunningSpd(120f);
        mob.UpdateWalkSpeed(40f);
        mob.Running = true;
#if UNITY_EDITOR
        var animator = go.AddComponent<Animator>();
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicController);
        Assert.IsNotNull(controller, "Monster_Basic controller required for creature chase tests");
        animator.runtimeAnimatorController = controller;
#endif
        _entities.RegisterNpc(MobId, mob);
        return mob;
    }

    static AttackDto AttackAt(Vector3 wireNearPlayer, int targetId)
    {
        var dto = new AttackDto();
        Vector3 pkt = VectorUtils.ConvertPosUnityToL2j(wireNearPlayer);
        dto.InitFromNet(MobId, targetId, 3, 0, (int)pkt.x, (int)pkt.y, (int)pkt.z, 0, 0, 0);
        return dto;
    }

    static CharMoveToLocationDto ChaseMove(Vector3 from, Vector3 to)
    {
        return CharMoveToLocationDto.FromUnity(MobId, to, from);
    }

    [Test]
    public void Attack_during_active_chase_does_not_horizontally_teleport_when_wire_leads_player()
    {
        Vector3 spawn = _mob.transform.position;
        Vector3 dest = new Vector3(10f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, dest));
        Assert.IsTrue(_moves.IsMoving(MobId));

        Vector3 wireMelee = new Vector3(9f, 0f, 0f);
        var attack = AttackAt(wireMelee, PlayerId);
        _actions.Set(_mob, EntityActionKind.Attack, attack);

        Assert.IsTrue(_moves.IsMoving(MobId), "creature chase must stay on MovementData through swing");
        float jump = VectorUtils.Distance2D(spawn, _mob.transform.position);
        Assert.LessOrEqual(jump, 0.05f, "Attack must not hard-snap horizontal pose ahead of interpolation");
    }

    [Test]
    public void Attack_before_move_still_preserves_visual_when_wire_leads_player()
    {
        Vector3 spawn = _mob.transform.position;
        Vector3 wireMelee = new Vector3(9f, 0f, 0f);
        var attack = AttackAt(wireMelee, PlayerId);
        _actions.Set(_mob, EntityActionKind.Attack, attack);

        float afterAttack = VectorUtils.Distance2D(spawn, _mob.transform.position);
        Assert.LessOrEqual(afterAttack, 0.05f);

        Vector3 dest = new Vector3(10f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, dest));
        Assert.IsTrue(_moves.IsMoving(MobId));
        Assert.LessOrEqual(VectorUtils.Distance2D(spawn, _mob.transform.position), 0.05f);
    }

    [Test]
    public void Chase_steps_toward_player_after_move_packet_without_attack_snap()
    {
        Vector3 spawn = _mob.transform.position;
        Vector3 dest = new Vector3(8f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, dest));
        MovementData move = _moves.GetMove(MobId);
        Assert.NotNull(move);

        float speed = _mob.Stats.UnitySpeedRun > 0.01f ? _mob.Stats.UnitySpeedRun : 4f;
        float advanced = 0f;
        for (int i = 0; i < 48; i++)
        {
            Vector3 before = _mob.transform.position;
            move.StepCharInfo(dest, speed);
            advanced = Mathf.Max(advanced, VectorUtils.Distance2D(before, _mob.transform.position));
        }

        Assert.Greater(advanced, 0.25f, "mob must visibly advance along chase leg");
        Assert.Greater(VectorUtils.Distance2D(spawn, _mob.transform.position), 0.25f);
        Assert.Less(VectorUtils.Distance2D(_mob.transform.position, dest), VectorUtils.Distance2D(spawn, dest));
    }

    [Test]
    public void Warp_beyond_1000_UU_hard_snaps_horizontally_during_chase()
    {
        Vector3 spawn = _mob.transform.position;
        float warpM = VectorUtils.ConvertL2UuToMeters(L2PawnRange.ChaseVisualMaxWarpUu);
        Vector3 wire = spawn + new Vector3(warpM + 5f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, new Vector3(10f, 0f, 0f)));
        Assert.IsTrue(_moves.IsMoving(MobId));

        L2PawnRange.TrySnapUserToPacket(_mob, wire, "warp test", _player);

        Assert.IsFalse(
            L2PawnRange.ShouldPreserveHorizontalChaseVisual(_mob, wire, _player),
            "warp wire must never qualify for chase preservation");
        Assert.Greater(
            VectorUtils.Distance2D(spawn, _mob.transform.position),
            warpM * 0.5f,
            "teleport-scale wire must hard-snap horizontal pose");
    }

    [Test]
    public void Snap_when_wire_does_not_lead_approach_target()
    {
        _mob.transform.position = new Vector3(10f, 0f, 0f);
        _player.transform.position = new Vector3(12f, 0f, 0f);
        Vector3 wire = new Vector3(5f, 0f, 0f);
        Vector3 spawn = _mob.transform.position;
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, new Vector3(11f, 0f, 0f)));
        Assert.IsTrue(_moves.IsMoving(MobId));
        Assert.IsFalse(L2PawnRange.WireLeadsApproachVisual(_mob, wire, _player));

        L2PawnRange.TrySnapUserToPacket(_mob, wire, "kiting lag wire", _player);

        Assert.LessOrEqual(
            VectorUtils.Distance2D(wire, _mob.transform.position),
            0.15f,
            "non-leading wire must snap mob toward server cell");
    }

    [Test]
    public void Dead_approach_target_does_not_enable_chase_preservation()
    {
        Vector3 spawn = _mob.transform.position;
        Vector3 wireNear = new Vector3(9f, 0f, 0f);
        _player.SetDead(true);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, new Vector3(10f, 0f, 0f)));
        Assert.IsTrue(_moves.IsMoving(MobId));
        Assert.IsFalse(L2PawnRange.IsValidApproachTarget(_player));

        L2PawnRange.TrySnapUserToPacket(_mob, wireNear, "attack vs corpse", _player);

        Assert.Greater(
            VectorUtils.Distance2D(spawn, _mob.transform.position),
            5f,
            "dead target must not suppress melee wire horizontal snap");
    }

    [Test]
    public void Null_approach_target_still_respects_warp_threshold()
    {
        float warpM = VectorUtils.ConvertL2UuToMeters(L2PawnRange.ChaseVisualMaxWarpUu);
        Vector3 spawn = _mob.transform.position;
        Vector3 wire = spawn + new Vector3(warpM + 3f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, new Vector3(10f, 0f, 0f)));
        Assert.IsTrue(L2PawnRange.ExceedsChaseVisualWarpThreshold(_mob, wire));

        L2PawnRange.TrySnapUserToPacket(_mob, wire, "warp without pawn", null);

        Assert.Greater(VectorUtils.Distance2D(spawn, _mob.transform.position), warpM * 0.5f);
    }

    [Test]
    public void Preserved_snap_keeps_identity_position_aligned_with_visual_root()
    {
        Vector3 spawn = _mob.transform.position;
        Vector3 wireMelee = new Vector3(9f, 0f, 0f);
        _mob.Identity.Position = spawn;
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, new Vector3(10f, 0f, 0f)));
        L2PawnRange.TrySnapUserToPacket(_mob, wireMelee, "melee wire", _player);

        Assert.LessOrEqual(VectorUtils.Distance2D(spawn, _mob.transform.position), 0.05f);
        Assert.LessOrEqual(
            VectorUtils.Distance2D(_mob.transform.position, _mob.Identity.Position),
            0.2f,
            "Identity.Position must track grounded visual root, not wire XZ alone");
    }

    [Test]
    public void Move_then_attack_sequence_keeps_interpolation_progress()
    {
        Vector3 spawn = _mob.transform.position;
        Vector3 dest = new Vector3(8f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Move, ChaseMove(spawn, dest));
        MovementData move = _moves.GetMove(MobId);
        float speed = _mob.Stats.UnitySpeedRun > 0.01f ? _mob.Stats.UnitySpeedRun : 4f;
        move.StepCharInfo(dest, speed);
        Vector3 afterOneStep = _mob.transform.position;

        Vector3 wireMelee = new Vector3(7.5f, 0f, 0f);
        _actions.Set(_mob, EntityActionKind.Attack, AttackAt(wireMelee, PlayerId));
        Assert.IsTrue(_moves.IsMoving(MobId));

        for (int i = 0; i < 32; i++)
            move.StepCharInfo(dest, speed);

        Assert.Greater(
            VectorUtils.Distance2D(spawn, _mob.transform.position),
            VectorUtils.Distance2D(spawn, afterOneStep) + 0.1f,
            "interpolation must continue after attack packet");
    }
}