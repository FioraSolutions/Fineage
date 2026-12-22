using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// MoveToPawn while swinging mirrors Mobius <c>isAttackingNow</c>: repaths queue until the swing ends.
/// </summary>
public sealed class LocalMoveToPawnChaseEditModeTests
{
    GameObject _machineGo;
    PlayerStateMachine _machine;
    PlayerStateMachine _previousMachine;

    [SetUp]
    public void SetUp()
    {
        _previousMachine = PlayerStatePacketServices.PlayerState;

        _machineGo = new GameObject("MoveToPawnChaseMachine");
        _machine = _machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(_machine, null);
        PlayerStatePacketServices.Bind(_machine);
        _machine.ChangeState(PlayerState.ATTACKING);
        // Attack intention Enter without AttackDto flips back to IDLE (IsSuccessAttack); set the latch
        // the way a real rx.Attack packet leaves it.
        SetIntentionWithoutEnter(_machine, Intention.INTENTION_ATTACK);
    }

    static void SetIntentionWithoutEnter(PlayerStateMachine machine, Intention intention)
    {
        FieldInfo field = typeof(PlayerStateMachine).GetField("_currentIntention",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        field.SetValue(machine, intention);
    }

    [TearDown]
    public void TearDown()
    {
        PlayerSwingSequence.Begin(0f);
        if (_machineGo != null)
            Object.DestroyImmediate(_machineGo);

        FieldInfo field = typeof(PlayerStatePacketServices).GetField("_playerState",
            BindingFlags.NonPublic | BindingFlags.Static);
        field?.SetValue(null, _previousMachine);
        _machineGo = null;
        _machine = null;
        _previousMachine = null;
    }

    [Test]
    public void Should_not_defer_while_idle_and_not_swinging()
    {
        _machine.ChangeState(PlayerState.RUNNING);
        _machine.ChangeIntention(Intention.INTENTION_MOVE_TO_PAWN);
        Assert.IsFalse(LocalMoveToPawnChase.ShouldDeferForSwing(_machine));
    }

    [Test]
    public void Should_defer_when_local_swing_is_active()
    {
        PlayerSwingSequence.Begin(3000f);
        Assert.IsTrue(LocalMoveToPawnChase.ShouldDeferForSwing(_machine));
    }

    [Test]
    public void Should_defer_during_attack_intention_while_attacking_state()
    {
        Assert.IsTrue(LocalMoveToPawnChase.ShouldDeferForSwing(_machine));
    }

    [Test]
    public void Queue_move_to_pawn_retains_model_until_explicit_flush()
    {
        GameObject pawnGo = new GameObject("chase-pawn");
        GameObject mobGo = new GameObject("chase-mob");
        try
        {
            Entity pawn = pawnGo.AddComponent<PlayerEntity>();
            Entity mob = mobGo.AddComponent<MonsterEntity>();
            var model = new ModelMovePawn(pawn, mob, 2f);
            PlayerSwingSequence.Begin(3000f);
            _machine.QueueMoveToPawn(model);
            Assert.IsNotNull(_machine.PendingMoveToPawn);
            Assert.AreSame(mob, _machine.PendingMoveToPawn.TarEntity());
        }
        finally
        {
            Object.DestroyImmediate(pawnGo);
            Object.DestroyImmediate(mobGo);
        }
    }
}