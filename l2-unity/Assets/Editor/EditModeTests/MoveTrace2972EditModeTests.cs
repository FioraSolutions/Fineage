using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2972 diagnostics-only move trace: default off, structured buffer, privacy, no movement drift.</summary>
public sealed class MoveTrace2972EditModeTests
{
    string _tempDiagDir;
    string _traceFile;

    [SetUp]
    public void SetUp()
    {
        L2Diag2781EditModeTestState.ResetDiagCache();
        MoveTrace2972EditModeTestState.Reset();
        Environment.SetEnvironmentVariable(MoveTrace2972.Variable, null);

        _tempDiagDir = Path.Combine(Path.GetTempPath(), "Fineage", "move-trace-2972-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDiagDir);
        _traceFile = Path.Combine(_tempDiagDir, MoveTrace2972.FileName);
        L2Diag2781EditModeTestState.SetTryCreateDirectory(_ => true);
        L2Diag2781EditModeTestState.ResetDiagCache();
        SetStatic(typeof(L2DiagPaths), "_cachedDiagDir", _tempDiagDir);
        SetStatic(typeof(L2DiagPaths), "_diagState", 1);
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable(MoveTrace2972.Variable, null);
        MoveTrace2972EditModeTestState.Reset();
        L2Diag2781EditModeTestState.SetTryCreateDirectory(null);
        L2Diag2781EditModeTestState.ResetDiagCache();
        try
        {
            if (Directory.Exists(_tempDiagDir))
                Directory.Delete(_tempDiagDir, true);
        }
        catch
        {
            // best-effort cleanup
        }
    }

    [Test]
    public void Trace_is_off_by_default_without_env()
    {
        Assert.IsFalse(MoveTrace2972.Enabled);
        MoveTrace2972.Record("should.not", "x=1");
        Assert.AreEqual(0, MoveTrace2972EditModeTestState.BufferedLineCount);
    }

    [Test]
    public void Env_enabled_records_clickId_animation_fields_and_flushes_without_pii()
    {
        Environment.SetEnvironmentVariable(MoveTrace2972.Variable, "1");
        MoveTrace2972EditModeTestState.Reset();
        L2Diag2781EditModeTestState.ResetDiagCache();
        SetStatic(typeof(L2DiagPaths), "_cachedDiagDir", _tempDiagDir);
        SetStatic(typeof(L2DiagPaths), "_diagState", 1);

        Assert.IsTrue(MoveTrace2972.Enabled);
        int click = MoveTrace2972.BeginClick();
        Assert.Greater(click, 0);

        MoveTrace2972.Record("probe", "field=1");
        MoveTrace2972Snapshot.Record("FLICKER_MARK");
        Assert.GreaterOrEqual(MoveTrace2972EditModeTestState.BufferedLineCount, 2);

        string[] lines = MoveTrace2972EditModeTestState.CopyBufferedLines();
        StringAssert.Contains("clickId=" + click, lines[0]);
        StringAssert.Contains("wall=", lines[0]);
        StringAssert.Contains("FLICKER_MARK", lines[^1]);

        MoveTrace2972.Flush();
        Assert.IsTrue(File.Exists(_traceFile));
        string fileText = File.ReadAllText(_traceFile);
        StringAssert.Contains("clickId=", fileText);
        StringAssert.Contains("FLICKER_MARK", fileText);
        StringAssert.DoesNotContain("Nikita", fileText);
        StringAssert.DoesNotContain("playerName=", fileText);
        Assert.IsFalse(fileText.Contains("@"));
    }

    [Test]
    public void Point_click_arrival_unchanged_with_trace_enabled()
    {
        Environment.SetEnvironmentVariable(MoveTrace2972.Variable, "1");
        MoveTrace2972EditModeTestState.Reset();
        SetStatic(typeof(L2DiagPaths), "_cachedDiagDir", _tempDiagDir);
        SetStatic(typeof(L2DiagPaths), "_diagState", 1);
        Assert.IsTrue(MoveTrace2972.Enabled);

        GameObject machineGo = new GameObject("TraceArrivalMachine");
        PlayerStateMachine machine = machineGo.AddComponent<PlayerStateMachine>();
        typeof(PlayerStateMachine).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(machine, null);
        machine.ChangeState(PlayerState.RUNNING);

        GameObject pawnGo = new GameObject("TraceArrivalPawn");
        CharacterController cc = pawnGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.2f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        PlayerEntity player = pawnGo.AddComponent<PlayerEntity>();
        player.Identity = new EntityIdentity { Id = 29722 };
        player.Running = true;
        DomainPacketServices.Bind(localPlayer: player);

        PlayerController pawn = pawnGo.AddComponent<PlayerController>();
        typeof(PlayerController).GetField("_intention", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, new PlayerIntentionSlot());
        typeof(PlayerController).GetField("_placement", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, new WorldPlacementAdapter());
        typeof(PlayerController).GetField("_spawned", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, new SpawnedEntityCatalog(new WorldEntityRegistry<Entity>()));
        pawn.Initialize();
        pawn.UpdateRunSpeed(10f);
        pawn.UpdateWalkSpeed(5f);
        ControllerPacketServices.Bind(player: pawn);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, machine);

        typeof(PlayerController).GetField("_moveTimer", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, L2PlayerMoveGait.WalkSeconds + 0.05f);
        typeof(PlayerController).GetField("_switchWalkToRun", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(pawn, true);
        pawnGo.transform.position = Vector3.zero;
        pawn.StopMove();

        const float distanceMeters = 0.3f;
        Vector3 destination = new Vector3(distanceMeters, 0f, 0f);
        pawn.MoveToPoint(new MovementTarget(destination, 0.1f, true));
        MethodInfo step = typeof(PlayerController).GetMethod("StepLocalMove", BindingFlags.Instance | BindingFlags.NonPublic);
        float deltaTime = 1f / 60f;
        Vector3 previous = pawnGo.transform.position;
        int steps = 0;
        while (pawn.RunningToDestination && steps < 20000)
        {
            step.Invoke(pawn, new object[] { deltaTime });
            Vector3 now = pawnGo.transform.position;
            float stepDist = VectorUtils.Distance2D(now, previous);
            Assert.LessOrEqual(stepDist, 10f * deltaTime * 1.2f + 0.001f);
            previous = now;
            steps++;
        }

        float finalDist = VectorUtils.Distance2D(pawnGo.transform.position, destination);
        Assert.Less(finalDist, 0.02f + 0.001f);

        MoveTrace2972.Record("arrival_test.done", "steps=" + steps);
        Assert.Greater(MoveTrace2972EditModeTestState.BufferedLineCount, 0);

        UnityEngine.Object.DestroyImmediate(pawnGo);
        UnityEngine.Object.DestroyImmediate(machineGo);
        DomainPacketServices.Bind(localPlayer: null);
        ControllerPacketServices.Bind(player: null);
        typeof(PlayerStatePacketServices).GetField("_playerState", BindingFlags.NonPublic | BindingFlags.Static)
            ?.SetValue(null, null);
    }

    static void SetStatic(Type type, string fieldName, object value)
    {
        FieldInfo field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic);
        if (field == null)
            throw new MissingFieldException(type.FullName, fieldName);
        field.SetValue(null, value);
    }
}