using System;
using System.Security.Cryptography;
using UnityEngine.InputSystem.XR;
using UnityEngine.SocialPlatforms;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class MoveAllCharacters
{
    public void AddMoveData(int id, MovementData data)
    {
        MovementData prev;
        if (_moveDict.TryGetValue(id, out prev) && prev != null && prev.IsMove())
            data.InheritMoveTimer(prev);
        _moveDict[id] = data;
    }

    public void CancelMove(int objId)
    {
        if (_moveDict.ContainsKey(objId))
        {
            MovementData data = _moveDict[objId];
            data.SetIsMove(false);
        }
    }

    public void Forget(int objId)
    {
        _moveDict.Remove(objId);
        _stoppedMoveData.Remove(objId);
        _removeListMove.Remove(objId);
        _reconciledStoppedMoves.Remove(objId);
    }

    public bool IsMoving(int objId)
    {
        if (_moveDict == null)
            return false;
        if (_moveDict.ContainsKey(objId))
        {
            MovementData data = _moveDict[objId];
            return data.IsMove();
        }

        return false;
    }

    public MovementData GetMove(int objId)
    {
        MovementData data;
        return _moveDict.TryGetValue(objId, out data) ? data : null;
    }

    public void ReplayUserGait(int objId)
    {
        MovementData move = GetMove(objId);
        if (move == null || move.GetEntity() == null)
            return;

        move.ForceReplayUserGait();
    }

}
