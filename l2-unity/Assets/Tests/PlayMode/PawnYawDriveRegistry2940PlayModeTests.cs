using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2940 PlayMode: pawn yaw drive lifecycle must unregister before <see cref="PawnYawDriveRegistry.StepAll"/>
/// so destroyed or pooled pawns do not throw <see cref="MissingReferenceException"/>.
/// </summary>
public sealed class PawnYawDriveRegistry2940PlayModeTests
{
    const float DesiredYaw = 90f;
    static readonly L2PawnYaw Yaw = new L2PawnYaw();

    static L2PawnYawDrive CreateDrive(float startYaw)
    {
        var go = new GameObject("PawnYaw2940");
        go.transform.rotation = Quaternion.Euler(0f, startYaw, 0f);
        var drive = go.AddComponent<L2PawnYawDrive>();
        drive.Bind(Yaw);
        return drive;
    }

    [UnityTest]
    public IEnumerator Destroy_mid_turn_unregisters_before_StepAll()
    {
        L2PawnYawDrive drive = CreateDrive(0f);
        drive.SetDesired(DesiredYaw, L2PawnYaw.RotationRateYaw);
        Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);
        Assert.IsTrue(drive.Active);

        Object.Destroy(drive.gameObject);
        yield return null;

        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
        Assert.DoesNotThrow(() => PawnYawDriveRegistry.StepAll(0.05f));
        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
    }

    [UnityTest]
    public IEnumerator Pool_mid_turn_reuse_SetDesired_same_target_still_rotates()
    {
        L2PawnYawDrive drive = CreateDrive(0f);
        drive.SetDesired(DesiredYaw, L2PawnYaw.RotationRateYaw);
        Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);

        PawnYawDriveRegistry.StepAll(0.05f);
        float yawAfterStep = drive.transform.eulerAngles.y;

        drive.gameObject.SetActive(false);
        yield return null;

        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
        Assert.IsFalse(drive.Active);

        drive.gameObject.SetActive(true);
        yield return null;

        Assert.IsFalse(drive.Active, "pooled pawn must not resume an old turn without a new SetDesired");

        float yawBeforeReuse = drive.transform.eulerAngles.y;
        drive.SetDesired(DesiredYaw, L2PawnYaw.RotationRateYaw);
        Assert.IsTrue(drive.Active);
        Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);

        for (int i = 0; i < 8; i++)
        {
            PawnYawDriveRegistry.StepAll(0.05f);
            yield return null;
        }

        float yawAfterReuse = drive.transform.eulerAngles.y;
        Assert.Greater(
            Mathf.Abs(Mathf.DeltaAngle(yawBeforeReuse, yawAfterReuse)),
            0.5f,
            "reused pawn must rotate toward the same target yaw after pool return");
        Assert.Greater(
            Mathf.Abs(Mathf.DeltaAngle(yawAfterStep, yawAfterReuse)),
            0.01f,
            "rotation must continue from pooled state, not a stale cached heading");

        Object.Destroy(drive.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Destroy_inactive_pawn_unregisters_before_StepAll()
    {
        L2PawnYawDrive drive = CreateDrive(0f);
        drive.SetDesired(DesiredYaw, L2PawnYaw.RotationRateYaw);
        drive.gameObject.SetActive(false);
        yield return null;

        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);

        Object.Destroy(drive.gameObject);
        yield return null;

        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
        Assert.DoesNotThrow(() => PawnYawDriveRegistry.StepAll(0.05f));
        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
    }

    [UnityTest]
    public IEnumerator Live_turn_unregisters_on_arrival_and_Stop_clears_registry()
    {
        const float nearTarget = DesiredYaw - 0.2f;
        L2PawnYawDrive drive = CreateDrive(nearTarget);
        drive.SetDesired(DesiredYaw, L2PawnYaw.RotationRateYaw);
        Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);

        PawnYawDriveRegistry.StepAll(0.1f);
        yield return null;

        Assert.IsFalse(drive.Active);
        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);

        drive.SetDesired(DesiredYaw + 90f, L2PawnYaw.RotationRateYaw);
        Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);
        drive.Stop();
        Assert.IsFalse(drive.Active);
        Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);

        Object.Destroy(drive.gameObject);
        yield return null;
    }
}