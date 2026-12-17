using System;
using UnityEngine;

public partial class UserGear : Gear
{
    protected override Transform GetLeftHandBone() {
        if (_leftHandBone == null) {
            _leftHandBone = transform.FindRecursive("Weapon_L_Bone");
        }

        return _leftHandBone;
    }

    protected override Transform GetRightHandBone() {
        if (_rightHandBone == null) {
            _rightHandBone = transform.FindRecursive("Weapon_R_Bone");
        }
        return _rightHandBone;
    }

    protected override Transform GetShieldBone() {
        if (_shieldBone == null) {
            _shieldBone = transform.FindRecursive("Shield_L_Bone");
        }
        return _shieldBone;
    }

    public void EquipHair(GameObject hair1Piece, GameObject hair2Piece)
    {
        DestroyStrayHairRoots();

        if (Hair1 != null)
            DestroyImmediate(Hair1);
        if (Hair2 != null)
            DestroyImmediate(Hair2);

        Hair1 = hair1Piece;
        Hair2 = hair2Piece;
        EnsureGearContainerResolved();
        Transform tr = _container.transform;
        if (Hair1 != null)
            Hair1.transform.SetParent(tr, false);
        if (Hair2 != null)
            Hair2.transform.SetParent(tr, false);

        _skinnedMeshSync?.SyncMesh();
    }

    /// <summary>
    /// Interlude hair: optional front (<c>_ah</c>) plus back (<c>_bh</c>) from <see cref="ModelTable"/>.
    /// Destroys any previously equipped hair and parents new pieces under the gear container.
    /// </summary>
    public void EquipAppearanceHair(
        ModelTable models,
        CharacterRaceAnimation raceId,
        byte hairStyle,
        byte hairColor)
    {
        if (models == null)
            throw new ArgumentNullException(nameof(models));

        EnsureGearContainerResolved();

        bool hasFront = models.HasHairMesh(raceId, hairStyle, hairColor, backHair: false);
        bool hasBack = models.HasHairMesh(raceId, hairStyle, hairColor, backHair: true);
        if (!hasFront && !hasBack)
        {
            throw new InvalidOperationException(
                "[UserGear] appearance has no hair meshes raceId=" + raceId
                + " style=" + hairStyle
                + " color=" + hairColor);
        }

        GameObject frontPiece = hasFront
            ? Instantiate(models.GetHairMeshOrThrow(raceId, hairStyle, hairColor, backHair: false))
            : null;
        GameObject backPiece = hasBack
            ? Instantiate(models.GetHairMeshOrThrow(raceId, hairStyle, hairColor, backHair: true))
            : null;

        EquipHair(frontPiece, backPiece);
    }

    /// <summary>Hair slot prefab roots use <c>{Race}_h_{style}_{color}_{ah|bh}</c> (see ModelTable.CacheHair).</summary>
    static bool IsHairPaperdollRootName(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
            return false;
        if (objectName.IndexOf("_h_", StringComparison.Ordinal) < 0)
            return false;
        return objectName.EndsWith("_ah", StringComparison.OrdinalIgnoreCase)
            || objectName.EndsWith("_bh", StringComparison.OrdinalIgnoreCase);
    }

    void DestroyStrayHairRoots()
    {
        EnsureGearContainerResolved();
        Transform container = _container.transform;
        Transform animRoot = _skinnedMeshSync != null ? _skinnedMeshSync.transform : null;
        for (int i = container.childCount - 1; i >= 0; i--)
        {
            Transform child = container.GetChild(i);
            if (animRoot != null && child == animRoot)
                continue;
            if (Face != null && child == Face.transform)
                continue;
            if (Hair1 != null && child == Hair1.transform)
                continue;
            if (Hair2 != null && child == Hair2.transform)
                continue;
            if (!IsHairPaperdollRootName(child.name))
                continue;
            DestroyImmediate(child.gameObject);
        }
    }
}
