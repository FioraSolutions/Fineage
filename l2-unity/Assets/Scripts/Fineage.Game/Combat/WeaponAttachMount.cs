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
    /// <summary>When set, fist weapons use the glove <c>e_Hand</c> inverse instead of identity-at-socket.</summary>
    public bool ApplyFistGloveSocketInverse { get; }
    public Vector3 FistGloveSocketInverseLocalPosition { get; }
    public Quaternion FistGloveSocketInverseLocalRotation { get; }

    public WeaponAttachMount(
        WeaponAttachSocket socket,
        string modelKey,
        bool mirrorScaleZ = false,
        bool doubleSidedMaterials = false,
        bool snapIdentityAtSocket = true,
        bool applyFistGloveSocketInverse = false,
        Vector3 fistGloveSocketInverseLocalPosition = default,
        Quaternion fistGloveSocketInverseLocalRotation = default)
    {
        Socket = socket;
        ModelKey = modelKey;
        MirrorScaleZ = mirrorScaleZ;
        DoubleSidedMaterials = doubleSidedMaterials;
        SnapIdentityAtSocket = snapIdentityAtSocket;
        ApplyFistGloveSocketInverse = applyFistGloveSocketInverse;
        FistGloveSocketInverseLocalPosition = fistGloveSocketInverseLocalPosition;
        FistGloveSocketInverseLocalRotation = fistGloveSocketInverseLocalRotation;
    }

    public WeaponAttachMount WithFistGloveSocketInverse(Vector3 localPosition, Quaternion localRotation) =>
        new WeaponAttachMount(
            Socket,
            ModelKey,
            MirrorScaleZ,
            DoubleSidedMaterials,
            snapIdentityAtSocket: false,
            applyFistGloveSocketInverse: true,
            fistGloveSocketInverseLocalPosition: localPosition,
            fistGloveSocketInverseLocalRotation: localRotation);
}
