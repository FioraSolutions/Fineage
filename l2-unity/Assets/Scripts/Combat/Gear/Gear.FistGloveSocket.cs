using UnityEngine;

public partial class Gear
{
    protected virtual bool TryGetEquippedGloveMeshKey(out string meshKey)
    {
        meshKey = null;
        return false;
    }

    protected bool TryResolveRaceDefaultGloveMeshKey(out string meshKey)
    {
        meshKey = null;
        string race = _raceId.ToString();
        string lower = race + "_m000_g";
        if (GloveEHandSocketMetadata.TryGet(lower, out _))
        {
            meshKey = lower;
            return true;
        }
        string upperM = race + "_M000_g";
        if (GloveEHandSocketMetadata.TryGet(upperM, out _))
        {
            meshKey = upperM;
            return true;
        }
        return false;
    }

    protected WeaponAttachMount EnrichFistMount(WeaponAttachMount mount, Weapongrp grp, bool rightHand)
    {
        if (!WeaponAttachFistGloveSocket.RequiresFistGloveSocketCorrection(grp))
            return mount;

        if (!TryGetEquippedGloveMeshKey(out string gloveKey) && !TryResolveRaceDefaultGloveMeshKey(out gloveKey))
        {
            Debug.LogError(
                "[Gear] Fist weapon attach: cannot resolve equipped glove mesh for e_Hand metadata "
                + "(race=" + _raceId + ", hand=" + (rightHand ? "R" : "L")
                + ", weaponModel=" + (grp.Model ?? "null") + ").");
            return mount;
        }

        if (!WeaponAttachFistGloveSocket.TryGetSocketInverseLocal(gloveKey, rightHand, out Vector3 pos, out Quaternion rot))
        {
            Debug.LogError(
                "[Gear] Fist weapon attach: missing e_Hand socket metadata for glove mesh '" + gloveKey
                + "' (race=" + _raceId + ", hand=" + (rightHand ? "R" : "L")
                + ", weaponModel=" + (grp.Model ?? "null") + ").");
            return mount;
        }

        return mount.WithFistGloveSocketInverse(pos, rot);
    }
}