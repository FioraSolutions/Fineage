using System;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.SocialPlatforms;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public partial class MoveAllCharacters : MonoBehaviour, IMoveAllCharacters
{
    public void OnDestroy()
    {
        if (ReferenceEquals(_instance, this))
            _instance = null;
        if (_moveDict == null)
            return; // duplicate destroyed in Awake: never initialized
        _moveDict.Clear();
        _removeListMove.Clear(); 
        _stoppedMoveData.Clear();
        _reconciledStoppedMoves.Clear();
        _removeListMove.Clear();

        _moveDict = null;
        _removeListMove = null;
        _stoppedMoveData = null;
        _reconciledStoppedMoves = null;
        _removeListMove = null;

        OnDestroyBurstBuffers();
        Destroy(gameObject);
    }
}
