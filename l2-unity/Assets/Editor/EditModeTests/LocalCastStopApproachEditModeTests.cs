using NUnit.Framework;
using System;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Mobius cast ↔ movement parity, client side (behavioural): a skill press never halts the local
/// pawn. <c>Player.checkUseMagicConditions</c> (Player.java:8194) and
/// <c>Creature.checkDoCastConditions</c> (Creature.java:1918) refuse with SystemMessage +
/// <c>ActionFailed</c> only and the run simply continues; <c>PlayerAI.thinkCast</c> (PlayerAI.java:266)
/// sends <c>clientStopMoving(null)</c> solely when the cast really starts. The client mirrors that:
/// the press path (<c>FineageZoneTransport</c>) only sends <c>UseSkill</c>, the hero halts on the
/// server's <c>MagicSkillUse</c> (<c>LocalCastStop.HaltForCast</c>) or a server <c>StopMove</c>
/// (<c>NewStopMoveIntention</c>), and a refusal (<c>Reject</c> / ActionFailed) leaves movement alone.
///
/// The pawn here is real: a <c>CharacterController</c> + <c>PlayerController</c> running its own
/// <c>Update</c> locomotion toward a <c>MovementTarget</c>, and a real <c>PlayerStateMachine</c>.
/// With the old press-side halt (<c>LocalCastStop.OnCastOrdered</c> → <c>StopMove</c>) the refusal
/// test below fails: the pawn stops on the press and never reaches its destination — run-in-place.
/// Reflection is used only to read <c>_movementTarget</c> and to restore the static bindings; the
/// behaviour under test runs through the real update loop.
/// </summary>
public sealed class LocalCastStopApproachEditModeTests
{
    const int SkillId = 8; // Sonic Focus — the reported case (max force charges while running)

    GameObject _pawnGo;
    GameObject _machineGo;
    GameObject _sessionGo;
    PlayerController _pawn;
    PlayerStateMachine _machine;
    NetSession _session;
    PlayerController _previousPlayer;
    PlayerStateMachine _previousMachine;
    NetSession _previousBoundSession;
    Vector3 _destination;

    [SetUp]
    public void SetUp()
    {
        _previousPlayer = ControllerPacketServices.Player;
        _previousMachine = PlayerStatePacketServices.PlayerState;
        _previousBoundSession = NetworkingPacketServices.BoundSession;

        _machineGo = new GameObject("LocalCastStopTestMachine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        // EditMode never calls Awake on AddComponent, so raise it by hand (as CastLeaseEditModeTests
        // does with OnDestroy): this binds the machine and creates its state/intention instances.
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        _machine.ChangeState(PlayerState.RUNNING);

        // A real (disconnected) NetSession so the transport's SendUseSkill is a wire no-op: the test
        // drives the press path, never the network. Without a bound session the static Session
        // getter would throw on NetSession.Instance.
        _sessionGo = new GameObject("LocalCastStopTestSession");
        NetSession.PrepareHostWithZoneClipAudio(NoOpZoneSessionClipAudio.Instance);
        _session = _sessionGo.AddComponent<NetSession>();
        typeof(NetSession).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_session, null);
        NetworkingPacketServices.Bind(session: _session);

        _pawnGo = new GameObject("LocalCastStopTestPawn");
        CharacterController cc = _pawnGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        _pawn = _pawnGo.AddComponent<PlayerController>();
        // The services GameLifetimeScope registers in production; without them the pawn's own
        // Update throws instead of walking (loud by design, hence the explicit wiring).
        typeof(PlayerController).GetField("_intention", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new PlayerIntentionSlot());
        typeof(PlayerController).GetField("_placement", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new WorldPlacementAdapter());
        typeof(PlayerController).GetField("_spawned", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(_pawn, new SpawnedEntityCatalog(new WorldEntityRegistry<Entity>()));
        _pawn.Initialize();
        _pawn.UpdateRunSpeed(10f);
        _pawn.UpdateWalkSpeed(5f);
        _pawn.StopMove();
        _destination = new Vector3(50f, 0f, 0f);
        _pawn.MoveToPoint(new MovementTarget(_destination, 0.1f, true));

        Assert.IsTrue(_pawn.RunningToDestination, "precondition: pawn is running toward its destination");
        Assert.AreEqual(PlayerState.RUNNING, _machine.State, "precondition: state machine is RUNNING");
    }

    [TearDown]
    public void TearDown()
    {
        if (_pawnGo != null)
            UnityEngine.Object.DestroyImmediate(_pawnGo);
        if (_machineGo != null)
            UnityEngine.Object.DestroyImmediate(_machineGo);
        if (_sessionGo != null)
            UnityEngine.Object.DestroyImmediate(_sessionGo);
        _pawnGo = null;
        _machineGo = null;
        _sessionGo = null;
        ControllerPacketServices.Bind(player: _previousPlayer);
        NetworkingPacketServices.Bind(session: _previousBoundSession);

        // PlayerStatePacketServices.Bind only stores non-null; restore the previous field directly.
        FieldInfo field = typeof(PlayerStatePacketServices).GetField("_playerState",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (_previousMachine == null || _previousMachine != _machine)
            field?.SetValue(null, _previousMachine);
        _previousPlayer = null;
        _previousMachine = null;
        _previousBoundSession = null;
    }

    static MovementTarget CurrentTarget(PlayerController pawn)
    {
        FieldInfo field = typeof(PlayerController).GetField("_movementTarget",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(field, "PlayerController._movementTarget");
        return (MovementTarget)field.GetValue(pawn);
    }

    /// <summary>Advance the pawn's own locomotion step by step.</summary>
    void RunLocomotion(int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            _pawn.Update();
            Physics.SyncTransforms();
        }
    }

    /// <summary>
    /// The reported bug, behaviourally: a running hero presses Sonic Focus at max charges. The press
    /// goes out (<c>RequestMagicSkillUseCommand</c> through the real transport), the zone refuses
    /// (<c>Reject</c> / ActionFailed — which on the client is <c>NoteReject</c>, a chat line only),
    /// and the hero must keep running to the very same destination and arrive there. Under the old
    /// press-side halt this stopped the pawn on the press and it ran in place forever.
    /// </summary>
    [Test]
    public void Refused_cast_while_running_keeps_the_run_to_the_same_destination()
    {
        Vector3 start = _pawn.transform.position;

        // 1) The press: real transport, real command. The session is disconnected, so the send is a
        //    no-op on the wire — exactly the point: the press path must not touch locomotion at all.
        var transport = new FineageZoneTransport();
        Assert.IsTrue(transport.TrySendGameCommand(new RequestMagicSkillUseCommand(SkillId, 0, 0)),
            "the press must be consumed by the transport");

        Assert.IsTrue(_pawn.RunningToDestination, "a skill press must never halt the pawn");
        Assert.AreEqual(_destination, CurrentTarget(_pawn).GetTarget(), "the press must not change the destination");

        // 2) The refusal arrives (ActionFailed equivalent). On the client it is only a system line:
        //    NetZoneDispatch case Reject -> NetSession.NoteReject (internal to its assembly, hence
        //    the reflection call — the entry point itself is the real one).
        MethodInfo noteReject = typeof(NetSession).GetMethod("NoteReject",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(noteReject, "NetSession.NoteReject");
        noteReject.Invoke(null, new object[] { "skill_unsuitable_terms", "UseSkill failed." });

        Assert.IsTrue(_pawn.RunningToDestination, "a cast refusal must not halt the pawn");
        Assert.AreEqual(_destination, CurrentTarget(_pawn).GetTarget(), "the refusal must not change the destination");

        // 3) The run goes on to the same destination and arrives. Step until arrival (a generous
        //    ceiling, not a fixed count): EditMode deltaTime differs between the editor host and
        //    the CI container, so a fixed step budget is host-dependent — the assertion is arrival.
        float DistanceToDestination() => Vector3.Distance(
            new Vector3(_pawn.transform.position.x, 0f, _pawn.transform.position.z),
            new Vector3(_destination.x, 0f, _destination.z));

        float travelled = 0f;
        for (int step = 0; step < 20_000 && DistanceToDestination() > 0.5f; step++)
        {
            Vector3 before = _pawn.transform.position;
            RunLocomotion(1);
            travelled += Vector3.Distance(before, _pawn.transform.position);
        }

        Assert.Greater(travelled, 0f, "the pawn must have travelled toward its destination");
        Assert.Less(DistanceToDestination(), Vector3.Distance(start, _destination) * 0.5f,
            "the pawn must close on the destination it was running to before the press");
        Assert.AreEqual(0f, DistanceToDestination(), 0.5f,
            "the pawn must arrive at the destination it was running to before the press");
    }

    /// <summary>
    /// Positive control: when the cast really starts, the server's <c>MagicSkillUse</c> halts the
    /// hero through <c>LocalCastStop.HaltForCast</c> (Mobius <c>thinkCast</c> → clientStopMoving).
    /// This is the ONLY cast-driven halt on the client.
    /// </summary>
    [Test]
    public void Server_magic_skill_use_halts_the_running_pawn()
    {
        LocalCastStop.HaltForCast();

        Assert.IsFalse(_pawn.RunningToDestination, "MagicSkillUse must halt the hero");
        Assert.AreNotEqual(PlayerState.RUNNING, _machine.State, "the run state must end on the cast halt");
        Assert.IsFalse(_machine.IsMoveToPawn, "a queued chase must not resume the run after the cast");
    }

    /// <summary>
    /// Positive control: a server <c>StopMove</c> halts the pawn through the stop-move intention —
    /// the other authoritative halt, independent of casting.
    /// </summary>
    [Test]
    public void Server_stop_move_halts_the_running_pawn()
    {
        // A real living Entity on the pawn: PlayerWorldApply.OnStopMove reads GetDead() on it.
        Entity entity = _pawnGo.AddComponent<Entity>();
        var dto = new StopMoveDto();
        var apply = new PlayerWorldApply();
        apply.OnStopMove(entity, dto);

        Assert.IsFalse(_pawn.RunningToDestination, "a server StopMove must halt the pawn");
        Assert.AreNotEqual(PlayerState.RUNNING, _machine.State, "the run state must end on StopMove");
    }

    /// <summary>
    /// The press-side halt API is gone for good: no <c>OnCastOrdered</c> / resume-on-reject guess may
    /// come back. (Behavioural coverage is above; this guards the API shape the regression needs.)
    /// </summary>
    [Test]
    public void Press_side_halt_api_does_not_exist()
    {
        Type stop = typeof(LocalCastStop);
        Assert.IsNull(stop.GetMethod("OnCastOrdered", BindingFlags.Public | BindingFlags.Static),
            "a skill press must never halt the pawn (Mobius: client stops only on MagicSkillUse)");
        Assert.IsNull(stop.GetMethod("OnCastRefused", BindingFlags.Public | BindingFlags.Static),
            "no resume-on-reject guess: a refusal touches no client movement at all");
        Assert.IsNull(stop.GetMethod("ShouldHaltOnPress", BindingFlags.Public | BindingFlags.Static));
        Assert.IsNull(stop.GetMethod("ShouldResumeRun", BindingFlags.Public | BindingFlags.Static));
        Assert.IsNull(stop.GetMethod("OnServerMove", BindingFlags.Public | BindingFlags.Static));
        Assert.IsNull(stop.GetMethod("OnCastResolved", BindingFlags.Public | BindingFlags.Static));
        Assert.IsNotNull(stop.GetMethod("HaltForCast", BindingFlags.Public | BindingFlags.Static),
            "the server MagicSkillUse halt must stay (thinkCast -> clientStopMoving)");
    }
}
