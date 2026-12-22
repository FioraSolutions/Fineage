using UnityEngine;

/// <summary>
/// Math helpers for glove <c>e_Hand</c> AttachCoords from Interlude UKX (effect socket on the glove mesh).
/// Not used at runtime weapon attach — weapons stay identity-at-skeleton-socket (handness 7 / dualfist).
/// </summary>
public static class WeaponAttachFistGloveSocket
{
    /// <summary>
    /// Interlude weapongrp handness for dual fist weapons.
    /// </summary>
    public const int DualfistHandness = 7;

    public static bool RequiresFistGloveSocketCorrection(Weapongrp grp)
    {
        if (grp == null)
            return false;
        return grp.Handness == DualfistHandness || grp.WeaponType == WeaponType.dualfist;
    }

    /// <summary>
    /// Returns bone-local position/rotation for a fist weapon child so identity at the glove socket is restored.
    /// </summary>
    public static bool TryGetSocketInverseLocal(
        string gloveMeshKey,
        bool rightHand,
        out Vector3 localPosition,
        out Quaternion localRotation)
    {
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;

        string canonicalKey = GloveEHandSocketMetadata.CanonicalMeshKey(gloveMeshKey);
        if (!GloveEHandSocketMetadata.TryGet(gloveMeshKey, out GloveEHandSocketMetadata.Entry entry))
        {
            Debug.LogError(
                "Fist weapon attach: missing e_Hand socket metadata for glove mesh '" + canonicalKey + "'");
            return false;
        }

        GloveEHandSocketMetadata.AttachCoords attach = PickAttach(entry, rightHand);
        if (attach == null)
        {
            Debug.LogError(
                "Fist weapon attach: missing e_Hand socket metadata for glove mesh '" + entry.mesh + "'");
            return false;
        }

        return TryGetSocketInverseLocal(attach, rightHand, out localPosition, out localRotation);
    }

    public static bool TryGetSocketInverseLocal(
        GloveEHandSocketMetadata.AttachCoords attach,
        bool rightHand,
        out Vector3 localPosition,
        out Quaternion localRotation)
    {
        localPosition = Vector3.zero;
        localRotation = Quaternion.identity;
        if (attach == null)
            return false;

        Vector3 origin = ReadVec3(attach.origin) * GloveEHandSocketMetadata.UeUnitToMetres;
        Quaternion rotation = RotationFromAxes(attach.axisX, attach.axisY, attach.axisZ);
        // Original Interlude exports carry e_Hand only on Weapon_R_Bone; left-hand fist mounts on
        // Weapon_L_Bone with the same translation when axes are identity (Z palm flip is MirrorScaleZ).

        Matrix4x4 socket = Matrix4x4.TRS(origin, rotation, Vector3.one);
        Matrix4x4 inverse = socket.inverse;
        localPosition = inverse.GetColumn(3);
        localRotation = inverse.rotation;
        return true;
    }

    static GloveEHandSocketMetadata.AttachCoords PickAttach(GloveEHandSocketMetadata.Entry entry, bool rightHand)
    {
        if (rightHand)
            return entry.right;
        if (entry.left != null)
            return entry.left;
        return entry.right;
    }

    static Vector3 ReadVec3(float[] components)
    {
        if (components == null || components.Length < 3)
            return Vector3.zero;
        return new Vector3(components[0], components[1], components[2]);
    }

    static Quaternion RotationFromAxes(float[] axisX, float[] axisY, float[] axisZ)
    {
        Vector3 x = ReadVec3(axisX);
        Vector3 y = ReadVec3(axisY);
        Vector3 z = ReadVec3(axisZ);
        if (x.sqrMagnitude < 1e-8f && y.sqrMagnitude < 1e-8f && z.sqrMagnitude < 1e-8f)
            return Quaternion.identity;

        var m = new Matrix4x4();
        m.SetColumn(0, new Vector4(x.x, x.y, x.z, 0f));
        m.SetColumn(1, new Vector4(y.x, y.y, y.z, 0f));
        m.SetColumn(2, new Vector4(z.x, z.y, z.z, 0f));
        m.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
        return m.rotation;
    }
}