using UnityEngine;

public readonly struct WeaponAttachMount
{
    public WeaponAttachSocket Socket { get; }
    public string ModelKey { get; }
    /// <summary>
    /// Mirrors local Z (<c>localScale.z = -|z|</c>) on <c>Weapon_L_Bone</c> when both hands share one weapon mesh.
    /// In retail Interlude rigs, <c>Weapon_R_Bone</c> and <c>Weapon_L_Bone</c> share +X (-thumb) and +Y (-knuckle forward)
    /// and flip only +Z across the palm/back-of-hand plane.
    /// </summary>
    public bool MirrorScaleZ { get; }
    public bool DoubleSidedMaterials { get; }
    public bool SnapIdentityAtSocket { get; }

    public WeaponAttachMount(
        WeaponAttachSocket socket,
        string modelKey,
        bool mirrorScaleZ = false,
        bool doubleSidedMaterials = false,
        bool snapIdentityAtSocket = true)
    {
        Socket = socket;
        ModelKey = modelKey;
        MirrorScaleZ = mirrorScaleZ;
        DoubleSidedMaterials = doubleSidedMaterials;
        SnapIdentityAtSocket = snapIdentityAtSocket;
    }
}
