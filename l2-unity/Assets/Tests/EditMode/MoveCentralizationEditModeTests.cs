using NUnit.Framework;
using UnityEngine;

public sealed class MoveCentralizationEditModeTests
{
  /// <summary>
  /// EditMode stand-in for a drive left in the registry after Unity destroys the host (no <see cref="L2PawnYawDrive.OnDestroy"/>).
  /// </summary>
  sealed class DestroyedRegistryBackstopStub : MonoBehaviour, IPawnYawDriveStep
  {
    public bool Active => true;

    public void StepFromMoveAllCharacters(float deltaTime)
    {
    }
  }
  [Test]
  public void Step10b_flags_route_through_MoveAllCharacters()
  {
    Assert.IsTrue(FineageMovementCentralization.RouteMoveNpcThroughMoveAllCharacters);
    Assert.IsTrue(FineageMovementCentralization.RoutePawnYawLateUpdateThroughMoveAllCharacters);
  }

  [Test]
  public void Pawn_yaw_registry_starts_empty()
  {
    Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
  }

  [Test]
  public void StepAll_removes_destroyed_Unity_drive_without_throwing()
  {
    var go = new GameObject("PawnYawStepAllBackstop");
    DestroyedRegistryBackstopStub stub = go.AddComponent<DestroyedRegistryBackstopStub>();
    PawnYawDriveRegistry.Register(stub);
    Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);

    Object.DestroyImmediate(go);

    Assert.AreEqual(1, PawnYawDriveRegistry.ActiveCountForTests);
    Assert.DoesNotThrow(() => PawnYawDriveRegistry.StepAll(0.016f));
    Assert.AreEqual(0, PawnYawDriveRegistry.ActiveCountForTests);
  }
}