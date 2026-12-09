using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

public partial class MoveAllCharacters
{
  readonly List<int> _burstMoveKeys = new List<int>(64);

  NativeArray<float3> _planPositions;
  NativeArray<float3> _planTargets;
  NativeArray<float> _planStopDistances;
  NativeArray<float> _planSpeeds;
  NativeArray<RemoteMovePlanResult> _planResults;
  int _planCapacity;

  void EnsurePlanCapacity(int count)
  {
    if (_planCapacity >= count)
      return;
    DisposePlanBuffers();
    _planCapacity = math.max(64, count);
    var persistent = Allocator.Persistent;
    _planPositions = new NativeArray<float3>(_planCapacity, persistent);
    _planTargets = new NativeArray<float3>(_planCapacity, persistent);
    _planStopDistances = new NativeArray<float>(_planCapacity, persistent);
    _planSpeeds = new NativeArray<float>(_planCapacity, persistent);
    _planResults = new NativeArray<RemoteMovePlanResult>(_planCapacity, persistent);
  }

  void DisposePlanBuffers()
  {
    if (_planCapacity == 0)
      return;
    if (_planPositions.IsCreated) _planPositions.Dispose();
    if (_planTargets.IsCreated) _planTargets.Dispose();
    if (_planStopDistances.IsCreated) _planStopDistances.Dispose();
    if (_planSpeeds.IsCreated) _planSpeeds.Dispose();
    if (_planResults.IsCreated) _planResults.Dispose();
    _planCapacity = 0;
  }

  void OnDestroyBurstBuffers()
  {
    DisposePlanBuffers();
  }

  bool TryQueueBurstRemoteMove(int key, Vector3 target, MovementData data)
  {
    if (!data.IsEntity())
      return false;

    Transform transform = data.GetTransform();
    if (transform == null)
      return false;

    if (data.IsOwnerDead() || !data.IsMove())
      return false;

    if (L2PawnWalkEntity.IsCharInfoPawn(data.GetEntity()))
      return false;

    Entity entity = data.GetEntity();
    if (entity is MonsterEntity || entity is NpcEntity)
      return false;

    _burstMoveKeys.Add(key);
    int slot = _burstMoveKeys.Count - 1;

    Vector3 before = transform.position;
    _planPositions[slot] = new float3(before.x, before.y, before.z);
    _planTargets[slot] = new float3(target.x, target.y, target.z);
    _planStopDistances[slot] = data.GetDistance();
    data.AdvanceMoveTimer();
    data.SyncUserGait();
    _planSpeeds[slot] = data.GetSpeed();
    return true;
  }

  void CompleteBurstRemoteMoves()
  {
    int count = _burstMoveKeys.Count;
    if (count == 0)
      return;

    using (FineagePerfProfiling.MoveBurstPlan.Auto())
    {
      var job = new RemoteMovePlanBurstJob
      {
          Positions = _planPositions,
          Targets = _planTargets,
          StopDistances = _planStopDistances,
          Speeds = _planSpeeds,
          DeltaTime = Time.deltaTime,
          Results = _planResults,
      };
      job.Schedule(count, 16).Complete();
    }

    for (int i = 0; i < count; i++)
    {
      int key = _burstMoveKeys[i];
      if (!_moveDict.TryGetValue(key, out MovementData data) || data == null)
        continue;

      RemoteMovePlanResult plan = _planResults[i];
      Transform transform = data.GetTransform();
      if (transform == null)
      {
        _removeListMove.Add(key);
        continue;
      }

      if (plan.Action == RemoteMovePlanResult.ActionFinished)
      {
        if (_moveDict.TryGetValue(key, out MovementData still) && still.GetMovementTarget() != null &&
            still.GetMovementTarget().TryGetTarget(out Vector3 dest))
          still.OnFinish(dest);
        _removeListMove.Add(key);
        data.SetLastPosition(transform.position);
        continue;
      }

      if (plan.Action == RemoteMovePlanResult.ActionNoOp)
      {
        data.SetLastPosition(transform.position);
        continue;
      }

      if (plan.Action == RemoteMovePlanResult.ActionMove)
      {
        var direction = new Vector3(plan.DirX, 0f, plan.DirZ);
        data.Move(direction, plan.EffectiveSpeed);
        data.SetLastPosition(transform.position);
      }
    }

    _burstMoveKeys.Clear();
  }

}
