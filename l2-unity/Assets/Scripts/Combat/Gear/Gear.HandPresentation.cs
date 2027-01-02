using UnityEngine;

public partial class Gear
{
    /// <summary>
    /// Rebind enchant and hero glow on the current hands and remove presentation anchors left on sockets.
    /// </summary>
    protected void AfterHandEquipmentChanged()
    {
        GearHandAttachedPresentation.ClearStrayAnchorsOnHandBones(
            GetRightHandBone(),
            GetLeftHandBone(),
            GetShieldBone());

        if (this is UserGear)
        {
            SyncEnchantGlows();
            SyncHeroWeaponGlows();
        }
    }
}