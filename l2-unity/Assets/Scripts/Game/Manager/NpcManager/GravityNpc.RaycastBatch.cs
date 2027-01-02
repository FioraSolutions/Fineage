using System.Collections.Generic;
using UnityEngine;

public partial class GravityNpc
{
  readonly List<int> _gravityBatchKeys = new List<int>(64);
  readonly List<Vector3> _gravityReferences = new List<Vector3>(64);
  readonly List<Transform> _gravityBodies = new List<Transform>(64);
  readonly List<Entity> _gravityEntities = new List<Entity>(64);
  readonly List<Vector3> _gravityFeet = new List<Vector3>(64);
  readonly List<GravityData> _gravityBatchData = new List<GravityData>(64);

  void StepGravityWithBatchRays()
  {
    _gravityBatchKeys.Clear();
    _gravityReferences.Clear();
    _gravityBodies.Clear();
    _gravityEntities.Clear();
    _gravityFeet.Clear();
    _gravityBatchData.Clear();

    foreach (KeyValuePair<int, GravityData> kvp in _dict)
    {
      GravityData data = kvp.Value;
      Entity entity = data.Entity;
      if (entity == null || data.IsDead())
      {
        _remove.Add(kvp.Key);
        continue;
      }

      Transform body = entity.transform;
      if (body == null || !body.gameObject.activeInHierarchy)
      {
        _remove.Add(kvp.Key);
        continue;
      }

      CharacterController controller = data.GetControllerToTypeEntity();
      // CharInfo XY stepping disables the capsule while moving; floor settle must continue (#3118).
      if (controller != null && !controller.gameObject.activeInHierarchy)
      {
        _remove.Add(kvp.Key);
        continue;
      }

      if (data.ArmFrames > 0)
      {
        data.ArmFrames--;
        continue;
      }

      Vector3 feet = body.position;
      float refY = feet.y;
      if (entity != null && entity.Identity != null)
        refY = PawnGroundingAuthority.LocomotionGroundReferenceY(entity, feet.y);

      _gravityBatchKeys.Add(kvp.Key);
      _gravityFeet.Add(feet);
      _gravityReferences.Add(new Vector3(feet.x, refY, feet.z));
      _gravityBodies.Add(body);
      _gravityEntities.Add(entity);
      _gravityBatchData.Add(data);
    }

    int count = _gravityReferences.Count;
    if (count == 0)
      return;

    IMoveRoster moves = MoveAllCharactersPacketServices.BoundMoves;

    for (int i = 0; i < count; i++)
    {
      Vector3 feet = _gravityFeet[i];
      Transform body = _gravityBodies[i];
      Entity entity = _gravityEntities[i];
      GravityData data = _gravityBatchData[i];
      float serverY = _gravityReferences[i].y;

      Vector3 serverAuth = entity != null && entity.Identity != null
        ? entity.Identity.ServerPosition
        : new Vector3(feet.x, serverY, feet.z);

      if (entity != null && PawnGroundingAuthority.ExemptFromWalkGroundClamp(entity))
        continue;

      bool locomotion = false;
      if (entity != null && entity.Identity != null && moves != null)
        locomotion = moves.IsMoving(entity.Identity.Id);

      bool feetOnWalkMesh = WorldPlacement.HasFloorWithin(feet, WorldGrounding.SnapToleranceMeters);
      if (data != null && !data.RestingAtFloor.ShouldProbeFloor(locomotion, serverAuth, feetOnWalkMesh))
        continue;

      Vector3 stood = PawnGroundingAuthority.KeepOnWalkGround(entity, feet);

      if (stood != feet)
      {
        WorldPlacement.ApplyPose(body.gameObject, stood, body.rotation);
        if (entity != null && entity.Identity != null)
          entity.Identity.Position = stood;
      }

      if (!locomotion && data != null)
        data.RestingAtFloor.MarkAtRestOnFloor(serverAuth);
    }
  }
}