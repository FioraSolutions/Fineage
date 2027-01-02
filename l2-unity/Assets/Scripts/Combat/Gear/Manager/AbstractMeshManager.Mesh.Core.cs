using UnityEngine;
using VContainer;

public partial class AbstractMeshManager : MonoBehaviour
{
    protected void SetTypeOtherGo(
        GameObject go,
        WeaponAttachMount mount,
        Transform[] allBone,
        float weaponScale = 1f,
        CharacterRaceAnimation? playerBody = null)
    {
        ApplyWeaponMount(go, mount, allBone, weaponScale, playerBody);
    }

    protected void SetType(
        WeaponAttachEquipMode mode,
        Weapongrp grp,
        Transform[] allBone,
        float weaponScale = 1f,
        CharacterRaceAnimation? playerBody = null)
    {
        if (_go == null || grp == null)
            return;
        WeaponAttachProfile profile = WeaponAttachProfileResolver.Resolve(grp, mode);
        if (profile.Mounts.Count == 0)
            return;
        ApplyWeaponMount(_go, profile.Mounts[0], allBone, weaponScale, playerBody);
    }

    public static void ApplyWeaponMount(
        GameObject go,
        WeaponAttachMount mount,
        Transform[] allBone,
        float weaponScale = 1f,
        CharacterRaceAnimation? playerBody = null,
        Weapongrp paperdollGrp = null,
        int paperdollItemId = 0,
        int wearerClanCrestId = 0)
    {
        if (go == null)
        {
            Debug.LogError("[Gear] ApplyWeaponMount: weapon GameObject is null; mesh was not attached.");
            return;
        }

        if (allBone == null)
        {
            Debug.LogError(
                "[Gear] ApplyWeaponMount: bone table is null for weapon=\"" + go.name
                + "\" socket=" + mount.Socket + "; mesh was not attached.");
            return;
        }

        int socketIndex = (int)mount.Socket;
        if (socketIndex < 0 || socketIndex >= allBone.Length)
        {
            Debug.LogError(
                "[Gear] ApplyWeaponMount: socket index out of range for weapon=\"" + go.name
                + "\" socket=" + mount.Socket + " index=" + socketIndex + "; mesh was not attached.");
            return;
        }

        Transform socket = allBone[socketIndex];
        if (socket == null)
        {
            Debug.LogError(
                "[Gear] ApplyWeaponMount: attach bone missing for weapon=\"" + go.name
                + "\" socket=" + mount.Socket + "; mesh was not attached.");
            return;
        }

        WeaponAttachApplicator.Apply(
            go, socket, mount, weaponScale, playerBody, paperdollGrp, paperdollItemId, wearerClanCrestId);
    }

    protected void SetTypeFromMount(
        WeaponAttachMount mount,
        Transform[] allBone,
        float weaponScale = 1f,
        CharacterRaceAnimation? playerBody = null,
        Weapongrp paperdollGrp = null,
        int paperdollItemId = 0,
        int wearerClanCrestId = 0)
    {
        ApplyWeaponMount(_go, mount, allBone, weaponScale, playerBody, paperdollGrp, paperdollItemId, wearerClanCrestId);
    }
}