using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static ModelTable;
using static Unity.Burst.Intrinsics.Arm;
using static UnityEngine.Rendering.DebugUI;
using System;

public partial class Gear
{
    private void ActivateGameObject(
        GameObject go,
        Weapongrp grp,
        WeaponAttachEquipMode mode,
        Transform[] refreshAllBone,
        int weaponItemId = 0)
    {
        if (go == null || grp == null)
            return;

        WeaponAttachProfile profile = WeaponAttachProfileResolver.Resolve(grp, mode);
        if (profile.Mounts.Count == 0)
            return;

        bool rightHand = mode != WeaponAttachEquipMode.LeftHand;
        WeaponAttachMount mount = EnrichFistMount(profile.Mounts[0], grp, rightHand);
        SetTypeFromMount(mount, refreshAllBone, WeaponWorldScale, _raceId, grp, weaponItemId, ResolveOwnerClanCrestId());
        go.SetActive(true);
    }

    private void ActivateDualHand(
        GameObject leftGo,
        GameObject rightGo,
        Weapongrp grp,
        Transform[] refreshAllBone,
        int weaponItemId = 0)
    {
        if (grp == null)
            return;
        WeaponAttachProfile profile = WeaponAttachProfileResolver.Resolve(grp, WeaponAttachEquipMode.BothHands);
        if (profile.Mounts.Count >= 2)
        {
            WeaponAttachMount rightMount = EnrichFistMount(profile.Mounts[0], grp, rightHand: true);
            WeaponAttachMount leftMount = EnrichFistMount(profile.Mounts[1], grp, rightHand: false);
            if (rightGo != null)
            {
                AbstractMeshManager.ApplyWeaponMount(
                    rightGo, rightMount, refreshAllBone, WeaponWorldScale, _raceId, grp, weaponItemId, ResolveOwnerClanCrestId());
                rightGo.SetActive(true);
            }
            if (leftGo != null)
            {
                AbstractMeshManager.ApplyWeaponMount(
                    leftGo, leftMount, refreshAllBone, WeaponWorldScale, _raceId, grp, weaponItemId, ResolveOwnerClanCrestId());
                leftGo.SetActive(true);
            }
            return;
        }

        if (rightGo != null && profile.Mounts.Count > 0)
        {
            AbstractMeshManager.ApplyWeaponMount(
                rightGo, profile.Mounts[0], refreshAllBone, WeaponWorldScale, _raceId, grp, weaponItemId, ResolveOwnerClanCrestId());
            rightGo.SetActive(true);
        }
    }

    private void ActivateArrow(GameObject go, string modelKey, Transform[] refreshAllBone)
    {
        if (go == null)
            return;
        var mount = new WeaponAttachMount(WeaponAttachSocket.RightHand, modelKey);
        AbstractMeshManager.ApplyWeaponMount(go, mount, refreshAllBone, WeaponWorldScale, _raceId);
        go.SetActive(true);
    }

    private void ErrorPrint(Weapon weapon , int weaponId)
    {
        if (weapon == null)
        {
            // Debug.LogWarning("Gear->EquipWeapon: Not Found item in database id " + weaponId);
        }

    }

    private void ApplyCombatStyleProfile(CombatStyleProfile profile)
    {
        _lastWeaponAnim = _weaponAnim;
        _combatStyle = profile ?? CombatStyleProfile.Unresolved;
        _weaponAnim = _combatStyle.AnimSuffix;
        _weaponRange = _combatStyle.AttackRangeUu;
    }

    /// <summary>Recompute stance from the weapon that drives pawn animations (right, left weapon, shield, bare).</summary>
    void RefreshCombatStyleFromEquippedWeapons()
    {
        if (_rightHandWeapon != null)
            UpdateCombatStyleFromWeapon(_rightHandWeapon);
        else if (_leftHandWeapon != null)
            UpdateCombatStyleFromWeapon(_leftHandWeapon);
        else if (_leftHandShield != null)
            UpdateCombatStyleFromWeapon(_leftHandShield);
        else
            ApplyCombatStyleProfile(CombatStyleProfileResolver.ResolveBareHand());
    }

    private void UpdateWeaponType(WeaponType weaponType)
    {
        ApplyCombatStyleProfile(CombatStyleProfileResolver.ResolveForWeaponType(weaponType));
    }

    private void UpdateCombatStyleFromWeapon(Weapon weapon)
    {
        int itemId = weapon != null ? weapon.Id : 0;
        Weapongrp grp = weapon?.Weapongrp;
        ApplyCombatStyleProfile(CombatStyleProfileResolver.Resolve(grp, itemId));
    }
}