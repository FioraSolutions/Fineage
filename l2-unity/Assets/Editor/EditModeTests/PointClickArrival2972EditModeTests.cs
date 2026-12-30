using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2972 PR 1: ground point clicks arrive smoothly (no 0.22 m snap); pawn chase keeps ring slack.
/// Fails on pre-fix <c>dev</c> for short clicks because <c>SetPositionServer</c> jumped within stop+slack.
/// </summary>
public sealed class PointClickArrival2972EditModeTests
{
    const int ObjectId = 29721;
    const float RunSpeed = 10f;
    const float FinalToleranceMeters = 0.02f;
    const float JumpToleranceFactor = 1.2f;

    static readonly float[] FrameDeltas = { 1f / 30f, 1f / 120f };
    static readonly float[] ClickDistancesMeters = { 0.15f, 0.3f, 1f, 5f };

    GameObject _pawnGo;
    GameObject _machineGo;
    PlayerController _pawn;
    PlayerStateMachine _machine;
    PlayerEntity _player;

    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    PlayerEntity _previousLocalPlayer;

    MethodInfo _stepLocalMove;

    [SetUp]
    public void SetUp()
    {
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousLocalPlayer = DomainPacketServices.LocalPlayer;

        _machineGo = new GameObject("PointArrival2972Machine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        _machine.ChangeState(PlayerState.RUNNING);

        _pawnGo = new GameObject("PointArrival2972Pawn");
        CharacterController cc = _pawnGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        _player = _pawnGo.AddComponent<PlayerEntity>();
        _player.Identity = new EntityIdentity { Id = ObjectId };
        _player.Running = true;
        DomainPacketServices.Bind(localPlayer: _player);

        _pawn = _pawnGo.AddComponent<PlayerController>();
        typeof(PlayerController).GetField("_intention", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new PlayerIntentionSlot());
        typeof(PlayerController).GetField("_placement", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new WorldPlacementAdapter());
        typeof(PlayerController).GetField("_spawned", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new SpawnedEntityCatalog(new WorldEntityRegistry<Entity>()));
        _pawn.Initialize();
        _pawn.UpdateRunSpeed(RunSpeed);
        _pawn.UpdateWalkSpeed(5f);

        ControllerPacketServices.Bind(player: _pawn);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, _machine);

        SkipWalkWindUp();
        _pawnGo.transform.position = Vector3.zero;
        _pawn.StopMove();

        _stepLocalMove = typeof(PlayerController).GetMethod("StepLocalMove",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(_stepLocalMove, "PlayerController.StepLocalMove(float)");
    }

    void TickMove(float deltaTime) => _stepLocalMove.Invoke(_pawn, new object[] { deltaTime });

    [TearDown]
    public void TearDown()
    {
        if (_pawnGo != null)
            Object.DestroyImmediate(_pawnGo);
        if (_machineGo != null)
            Object.DestroyImmediate(_machineGo);

        ControllerPacketServices.Bind(player: _previousPlayer);
        DomainPacketServices.Bind(localPlayer: _previousLocalPlayer);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, _previousMachine);
    }

    void SkipWalkWindUp()
    {
        typeof(PlayerController).GetField("_moveTimer", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, L2PlayerMoveGait.WalkSeconds + 0.05f);
        typeof(PlayerController).GetField("_switchWalkToRun", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, true);
    }

    [Test]
    public void Point_target_kind_is_inferred_from_vector_goal()
    {
        var point = new MovementTarget(new Vector3(1f, 0f, 0f), 0.1f, true);
        Assert.AreEqual(MovementTargetKind.Point, point.Kind);
        Assert.IsTrue(point.IsPointTarget());
    }

    [Test]
    public void Pawn_chase_target_kind_is_inferred_from_transform_goal()
    {
        var go = new GameObject("pawnKind");
        try
        {
            var chase = new MovementTarget(go.transform, 2f, true);
            Assert.AreEqual(MovementTargetKind.PawnChase, chase.Kind);
            Assert.IsTrue(chase.IsPawnChaseTarget());
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Point_click_at_multiple_distances_smooth_arrival(
        [ValueSource(nameof(FrameDeltas))] float deltaTime,
        [ValueSource(nameof(ClickDistancesMeters))] float distanceMeters)
    {
        Vector3 destination = new Vector3(distanceMeters, 0f, 0f);
        var target = new MovementTarget(destination, 0.1f, true);
        Assert.AreEqual(MovementTargetKind.Point, target.Kind);

        _pawnGo.transform.position = Vector3.zero;
        _pawn.MoveToPoint(target);
        Assert.IsTrue(_pawn.RunningToDestination);

        Vector3 previous = _pawnGo.transform.position;
        float maxStep = 0f;
        int steps = 0;
        const int maxIterations = 20000;

        while (_pawn.RunningToDestination && steps < maxIterations)
        {
            TickMove(deltaTime);
            Vector3 now = _pawnGo.transform.position;
            float step = VectorUtils.Distance2D(now, previous);
            maxStep = Mathf.Max(maxStep, step);
            float limit = RunSpeed * deltaTime * JumpToleranceFactor;
            Assert.LessOrEqual(step, limit,
                $"frame jump too large at dt={deltaTime:F4}s distance={distanceMeters:F2}m step={step:F4} limit={limit:F4}");
            previous = now;
            steps++;
        }

        Assert.IsFalse(_pawn.RunningToDestination, "locomotion should finish");
        float finalDist = VectorUtils.Distance2D(_pawnGo.transform.position, destination);
        Assert.Less(finalDist, FinalToleranceMeters,
            $"final position should be within 2 cm of click (dt={deltaTime:F4}s req={distanceMeters:F2}m actual={finalDist:F4}m maxStep={maxStep:F4})");
    }

    [Test]
    public void MoveToPawn_stops_at_attack_ring_without_locomotion_flicker()
    {
        GameObject mobGo = new GameObject("Mob2972");
        CharacterController mobCc = mobGo.AddComponent<CharacterController>();
        mobCc.height = 1.8f;
        mobCc.radius = 0.3f;
        mobCc.center = new Vector3(0f, 0.9f, 0f);
        var mob = mobGo.AddComponent<MonsterEntity>();
        mob.Identity = new EntityIdentity { Id = ObjectId + 1 };
        mobGo.transform.position = new Vector3(6f, 0f, 0f);

        const float stopMeters = 2f;
        float deltaTime = 1f / 60f;
        _pawnGo.transform.position = Vector3.zero;
        _machine.IsMoveToPawn = true;
        _pawn.MoveToPoint(new MovementTarget(mobGo.transform, stopMeters, true));

        int runToggles = 0;
        bool wasRunning = _pawn.RunningToDestination;
        int steps = 0;
        while (_pawn.RunningToDestination && steps < 50000)
        {
            bool running = _pawn.RunningToDestination;
            if (running != wasRunning)
                runToggles++;
            wasRunning = running;

            TickMove(deltaTime);
            steps++;
        }

        float toMob = VectorUtils.Distance2D(_pawnGo.transform.position, mobGo.transform.position);
        Assert.LessOrEqual(toMob, stopMeters + ChaseStopRing.ArrivalSlackMeters + 0.05f,
            "should stop within chase slack of the ring");
        Assert.Greater(toMob, stopMeters - 0.15f, "should not run through the mob ring");
        Assert.LessOrEqual(runToggles, 2,
            "RunningToDestination should not oscillate during a straight approach");

        Object.DestroyImmediate(mobGo);
    }

    [Test]
    public void Fast_repeated_point_clicks_while_running_do_not_stop_or_jump()
    {
        float deltaTime = 1f / 60f;
        _pawnGo.transform.position = Vector3.zero;
        _pawn.MoveToPoint(new MovementTarget(new Vector3(8f, 0f, 0f), 0.1f, true));

        Vector3 previous = _pawnGo.transform.position;
        for (int i = 0; i < 40; i++)
        {
            if (i == 10)
                _pawn.MoveToPoint(new MovementTarget(new Vector3(6f, 0f, 4f), 0.1f, true));
            if (i == 25)
                _pawn.MoveToPoint(new MovementTarget(new Vector3(2f, 0f, 7f), 0.1f, true));

            Assert.IsTrue(_pawn.RunningToDestination, $"click retarget must not StopMove at frame {i}");
            TickMove(deltaTime);
            Vector3 now = _pawnGo.transform.position;
            float step = VectorUtils.Distance2D(now, previous);
            Assert.LessOrEqual(step, RunSpeed * deltaTime * JumpToleranceFactor,
                $"retarget frame {i} must not teleport");
            previous = now;
        }
    }
}