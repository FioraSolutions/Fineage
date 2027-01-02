using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2121: dialog / StopRotation heading turns step at retail RotationRateYaw instead of a single-frame quaternion snap.
/// Teleports still hard-snap position and heading together.
/// </summary>
public sealed class DialogSnapTurn2121EditModeTests
{
    const int HeadingEast = 16_384;

    readonly List<GameObject> _spawned = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Object.DestroyImmediate(_spawned[i]);
        }

        _spawned.Clear();
        PawnYawDriveRegistry.StepAll(0f);
    }

    NpcEntity SpawnNpc(Vector3 position, float startYaw)
    {
        var go = new GameObject("dialog-turn-npc");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, startYaw, 0f));
        var npc = go.AddComponent<NpcEntity>();
        npc.Identity = new EntityIdentity { Id = 9002 };
        _spawned.Add(go);
        return npc;
    }

    static float Yaw(Transform t) => t.eulerAngles.y;

    static void StepYawDrives(float deltaSeconds)
    {
        PawnYawDriveRegistry.StepAll(deltaSeconds);
    }

    [Test]
    public void Heading_only_StopRotation_rotates_smoothly_at_RotationRateYaw()
    {
        NpcEntity npc = SpawnNpc(Vector3.zero, startYaw: 0f);
        float desiredYaw = VectorUtils.HeadingToUnityQuaternionForNpc(HeadingEast);

        EntityWorldApply.SnapTransform(npc, npc.transform.position, HeadingEast);

        L2PawnYawDrive drive = npc.GetComponent<L2PawnYawDrive>();
        Assert.NotNull(drive, "heading-only correction must start L2PawnYawDrive");
        Assert.IsTrue(drive.Active, "turn must be active immediately after RequestYaw");

        float yawRightAfterApply = Yaw(npc.transform);
        Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yawRightAfterApply, desiredYaw)), 5f,
            "heading-only turn must not snap to the server heading on the same frame");

        float beforeStep = yawRightAfterApply;
        const float stepSeconds = 0.05f;
        StepYawDrives(stepSeconds);
        float afterOneStep = Yaw(npc.transform);
        Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(beforeStep, afterOneStep)), 0.01f,
            "yaw must advance on the first simulation step");
        Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(afterOneStep, desiredYaw)), 1f,
            "one step must not finish a large turn");

        float maxStep = new L2PawnYaw().DegreesPerSecond(L2PawnYaw.RotationRateYaw) * stepSeconds;
        Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(beforeStep, afterOneStep)), maxStep + 0.5f,
            "per-step yaw must respect RotationRateYaw");

        for (int i = 0; i < 240; i++)
            StepYawDrives(stepSeconds);

        Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(Yaw(npc.transform), desiredYaw)), L2PawnYaw.ArriveDeg + 0.01f,
            "turn must settle on the server heading");
        Assert.IsFalse(drive.Active, "drive must deactivate after arrival");
    }

    [Test]
    public void Teleport_with_heading_still_snaps_yaw_immediately()
    {
        const float startYaw = 12f;
        var go = new GameObject("teleport-npc");
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, startYaw, 0f));
        NpcEntity npc = go.AddComponent<NpcEntity>();
        _spawned.Add(go);
        Vector3 teleport = new Vector3(25f, 0f, 40f);
        float desiredYaw = VectorUtils.HeadingToUnityQuaternionForNpc(HeadingEast);

        EntityWorldApply.SnapTransform(npc, teleport, HeadingEast);

        Assert.AreEqual(teleport.x, npc.transform.position.x, 1e-3f);
        Assert.AreEqual(teleport.z, npc.transform.position.z, 1e-3f);
        Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(Yaw(npc.transform), desiredYaw)), L2PawnYaw.ArriveDeg + 0.01f,
            "teleport correction must snap heading on the same frame");

        L2PawnYawDrive drive = npc.GetComponent<L2PawnYawDrive>();
        if (drive != null)
            Assert.IsFalse(drive.Active, "teleport must not leave a smooth-turn drive running");
    }
}