using UnityEngine;

/// <summary>
/// Local hero gear. Hand/shield sockets live on this pawn's animation rig — never on
/// <see cref="AnimationPacketServices.PlayerAnimation"/>, which may still reference the lobby pawn
/// until <see cref="PlayerAnimationController.Initialize"/> runs during world spawn (#2521).
/// </summary>
public class PlayerGear : UserGear
{
    Transform LocalAnimationRigRoot()
    {
        PlayerAnimationController playerAnim = GetComponentInChildren<PlayerAnimationController>(true);
        if (playerAnim != null)
            return playerAnim.transform;

        NetworkAnimationController networkAnim = GetComponentInChildren<NetworkAnimationController>(true);
        if (networkAnim != null)
            return networkAnim.transform;

        Debug.LogError(
            "[PlayerGear] local pawn has no PlayerAnimationController or NetworkAnimationController objectId="
            + _ownerId + " root=" + name);
        return transform;
    }

    protected override Transform GetLeftHandBone()
    {
        if (_leftHandBone == null)
        {
            _leftHandBone = LocalAnimationRigRoot().FindRecursive("Weapon_L_Bone");
            if (_leftHandBone == null)
            {
                Debug.LogError(
                    "[PlayerGear] Weapon_L_Bone missing on local pawn objectId=" + _ownerId + " root=" + name);
            }
        }

        return _leftHandBone;
    }

    protected override Transform GetRightHandBone()
    {
        if (_rightHandBone == null)
        {
            _rightHandBone = LocalAnimationRigRoot().FindRecursive("Weapon_R_Bone");
            if (_rightHandBone == null)
            {
                Debug.LogError(
                    "[PlayerGear] Weapon_R_Bone missing on local pawn objectId=" + _ownerId + " root=" + name);
            }
        }

        return _rightHandBone;
    }

    protected override Transform GetShieldBone()
    {
        if (_shieldBone == null)
        {
            _shieldBone = LocalAnimationRigRoot().FindRecursive("Shield_L_Bone");
            if (_shieldBone == null)
            {
                Debug.LogError(
                    "[PlayerGear] Shield_L_Bone missing on local pawn objectId=" + _ownerId + " root=" + name);
            }
        }

        return _shieldBone;
    }

    public string GetNameWeapon()
    {
        return _weaponAnim;
    }
}