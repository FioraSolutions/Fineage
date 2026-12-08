using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public sealed partial class CombatFacingService : MonoBehaviour
{
    private const string LogPrefix = "[CombatFacing]";

    private static CombatFacingService _instance;

    [Obsolete("Use CombatPacketServices.Facing or [Inject] CombatFacingService instead")]
    public static CombatFacingService Instance => _instance;

    [Inject] WeapongrpTable _weaponGrps;
    [Inject] L2PawnYaw _pawnYaw;

    private PlayerController Player =>
        ServicePacketServices.Player
        ?? WorldApplyPacketServices.Player
        ?? ControllerPacketServices.Player;

    private static WeapongrpTable Weapons
    {
        get
        {
            if (_instance != null && _instance._weaponGrps != null)
                return _instance._weaponGrps;
            return TablePacketServices.WeaponGrps;
        }
    }


    [SerializeField] private float _speed = 10f;
    [SerializeField] private float _angleThreshold = 3f;

    private PawnFacingTracker _tracker;

    /// <summary>One tracker for every pawn; built on first use because <see cref="_pawnYaw"/> is injected after Awake.</summary>
    private PawnFacingTracker Tracker
    {
        get
        {
            if (_tracker != null)
                return _tracker;
            if (_pawnYaw == null)
                throw new InvalidOperationException(LogPrefix + " L2PawnYaw was not injected; cannot turn pawns");
            _tracker = new PawnFacingTracker(_pawnYaw);
            return _tracker;
        }
    }

    public int ActiveCount => _tracker != null ? _tracker.ActiveCount : 0;
    public bool IsActive => ActiveCount > 0;

    /// <summary>
    /// Start / replace tracking for <paramref name="objectId"/> until <see cref="EndFollow(int)"/>.
    /// </summary>



    /// <summary>End follow for local player (convenience for current call sites).</summary>


}
