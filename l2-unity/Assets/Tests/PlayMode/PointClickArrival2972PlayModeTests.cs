using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2972 PR 1: integration smoke at real frame deltas (30 / 120 FPS caps).
/// Deterministic distance checks live in <see cref="PointClickArrival2972EditModeTests"/>.
/// </summary>
public sealed class PointClickArrival2972PlayModeTests
{
    const float RunSpeed = 10f;

    [UnityTest]
    public IEnumerator Short_point_click_arrives_without_single_frame_pop_at_30_fps(
        [Values(30, 120)] int targetFps)
    {
        int previousFps = Application.targetFrameRate;
        Application.targetFrameRate = targetFps;
        try
        {
            yield return RunShortClickArrivalSmoke(0.3f, targetFps);
        }
        finally
        {
            Application.targetFrameRate = previousFps;
        }
    }

    static IEnumerator RunShortClickArrivalSmoke(float distanceMeters, int targetFps)
    {
        var pawnGo = new GameObject("PlayMode2972Pawn");
        CharacterController cc = pawnGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        var player = pawnGo.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = 29722 };
        player.Running = true;
        DomainPacketServices.Bind(localPlayer: player);

        var machineGo = new GameObject("PlayMode2972Machine");
        var machine = machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(machine, null);
        machine.ChangeState(PlayerState.RUNNING);

        PlayerController pawn = pawnGo.AddComponent<PlayerController>();
        typeof(PlayerController).GetField("_intention", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, new PlayerIntentionSlot());
        typeof(PlayerController).GetField("_placement", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, new WorldPlacementAdapter());
        typeof(PlayerController).GetField("_spawned", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, new SpawnedEntityCatalog(new WorldEntityRegistry<Entity>()));
        pawn.Initialize();
        pawn.UpdateRunSpeed(RunSpeed);
        pawn.UpdateWalkSpeed(5f);
        ControllerPacketServices.Bind(player: pawn);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, machine);

        typeof(PlayerController).GetField("_moveTimer", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, L2PlayerMoveGait.WalkSeconds + 0.05f);
        typeof(PlayerController).GetField("_switchWalkToRun", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, true);

        Vector3 destination = new Vector3(distanceMeters, 0f, 0f);
        pawn.MoveToPoint(new MovementTarget(destination, 0.1f, true));
        Assert.AreEqual(MovementTargetKind.Point, new MovementTarget(destination, 0.1f, true).Kind);

        float expectedDt = 1f / targetFps;
        Vector3 previous = pawnGo.transform.position;
        int frames = 0;
        const int maxFrames = 3600;

        while (pawn.RunningToDestination && frames < maxFrames)
        {
            yield return null;
            Vector3 now = pawnGo.transform.position;
            float step = VectorUtils.Distance2D(now, previous);
            Assert.LessOrEqual(step, RunSpeed * expectedDt * 1.5f + 0.001f,
                $"PlayMode pop at {targetFps} FPS frame {frames}");
            previous = now;
            frames++;
        }

        float finalDist = VectorUtils.Distance2D(pawnGo.transform.position, destination);
        Assert.Less(finalDist, 0.02f, $"PlayMode final offset at {targetFps} FPS");

        Object.Destroy(machineGo);
        Object.Destroy(pawnGo);
    }
}