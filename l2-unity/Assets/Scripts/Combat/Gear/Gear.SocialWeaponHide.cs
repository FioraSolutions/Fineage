using System;
using UnityEngine;

public partial class Gear
{
    bool _socialHideRightHandMesh;
    bool _socialHideLeftHandMesh;

    /// <summary>Retail <c>bHideRightHandMesh</c> / <c>bHideLeftHandMesh</c> during a wire social gesture.</summary>
    public void ApplySocialWeaponMeshHide(bool hideRightHandMesh, bool hideLeftHandMesh)
    {
        _socialHideRightHandMesh = hideRightHandMesh;
        _socialHideLeftHandMesh = hideLeftHandMesh;
        RefreshSocialWeaponMeshVisibility();
    }

    /// <summary>Retail <c>AnimEnd</c> clears both hand hide flags.</summary>
    public void ClearSocialWeaponMeshHide()
    {
        if (!_socialHideRightHandMesh && !_socialHideLeftHandMesh)
            return;
        _socialHideRightHandMesh = false;
        _socialHideLeftHandMesh = false;
        RefreshSocialWeaponMeshVisibility();
    }

    void RefreshSocialWeaponMeshVisibility()
    {
        SetPrefixedChildMeshesActive(GetRightHandBone(), weaponName, !_socialHideRightHandMesh);
        SetPrefixedChildMeshesActive(GetLeftHandBone(), weaponName, !_socialHideLeftHandMesh);
        SetPrefixedChildMeshesActive(GetShieldBone(), shieldName, !_socialHideLeftHandMesh);
    }

    static void SetPrefixedChildMeshesActive(Transform bone, string prefix, bool active)
    {
        if (bone == null || string.IsNullOrEmpty(prefix))
            return;

        for (int i = 0; i < bone.childCount; i++)
        {
            Transform child = bone.GetChild(i);
            if (child == null || !child.name.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            child.gameObject.SetActive(active);
        }
    }
}