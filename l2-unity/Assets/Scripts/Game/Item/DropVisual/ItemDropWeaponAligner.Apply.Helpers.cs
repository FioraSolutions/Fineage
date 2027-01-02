using UnityEngine;
using System;

public sealed partial class ItemDropWeaponAligner
{
    static bool TryGetBladeMarkers(Transform root, out Transform bladeBase, out Transform bladeTip)
    {
        bladeBase = null;
        bladeTip = null;
        if (root == null)
            return false;

        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            string name = all[i].name;
            if (IsBladeTipName(name))
                bladeTip = all[i];
            else if (IsBladeBaseName(name))
                bladeBase = all[i];
        }

        return bladeBase != null && bladeTip != null && bladeBase != bladeTip;
    }

    static bool IsBladeTipName(string name)
    {
        return name.EndsWith("Tip", System.StringComparison.OrdinalIgnoreCase) ||
               name.IndexOf("_Tip", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsBladeBaseName(string name)
    {
        return name.EndsWith("Base", System.StringComparison.OrdinalIgnoreCase) ||
               name.IndexOf("_Base", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static float LongestMeshAxis(GameObject go) => WeaponSwordMarkerBake.LongestMeshWorldAxis(go);
}
