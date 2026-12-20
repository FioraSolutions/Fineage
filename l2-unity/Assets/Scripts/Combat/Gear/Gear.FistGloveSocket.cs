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
        // Retail Pawn weapon actors parent to skeleton Weapon_R_Bone / Weapon_L_Bone with identity
        // local transform (same contract as swords — see WeaponAttachApplicator and
        // Docs/FIST_WEAPON_MOUNT_INVESTIGATION.md §2.4). Glove UKX e_Hand AttachCoords describe
        // emitter / effect anchors on the cosmetic glove mesh, not the weapon mount offset;
        // applying that socket (or its inverse) on the skeleton socket shifts fists ~8–30 cm off the
        // palm (#2577 regression).
        return mount;
    }
}