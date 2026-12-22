using System;
using UnityEngine;
using VContainer;

public partial class CharacterBuilder : MonoBehaviour
{
    static void RememberVisual(PooledUserVisual visual, PlayerAppearance appearance)
    {
        visual.Built = true;
        visual.Face = appearance.FaceByte;
        visual.HairStyle = appearance.HairStyleByte;
        visual.HairColor = appearance.HairColorByte;
    }

    public GameObject ReplaceNewPawnFace(CharacterRaceAnimation raceId , byte _face , byte hairColor , byte hairStyle) {
        GameObject entity = InstantiateActorContainer(Models.GetContainer(raceId, EntityType.Pawn));

        UserGear gear = entity.GetComponent<UserGear>();
        if (gear == null)
            return entity;

        gear.EnsureGearContainerResolved();
        GameObject face = SpawnPiece(Models.GetFace(raceId, _face), gear.GearContainerTransform);
        if (face != null)
            gear.EquipFace(face);
        gear.EquipAppearanceHair(Models, raceId, hairStyle, hairColor);

        return entity;
    }

    /// <summary>
    /// Interlude body container only. Face/hair must be attached after
    /// <see cref="UserGear.Initialize"/> via <see cref="AttachFaceAndHair"/> so pieces
    /// parent under the gear container and SkinnedMeshSync (#933 elf/face residual).
    /// </summary>
    public GameObject BuildCharacterBaseInterlude(CharacterRaceAnimation raceId, PlayerAppearance appearance, EntityType entityType) {
        GameObject prototype = Models.GetContainer(raceId, entityType);
        if (prototype == null) {
            return null;
        }

        return InstantiateActorContainer(prototype);
    }

    /// <summary>Spawn face/hair and Equip* after UserGear.Initialize (#933).</summary>
    public void AttachFaceAndHair(UserGear gear, CharacterRaceAnimation raceId, PlayerAppearance appearance)
    {
        if (gear == null || appearance == null || Models == null)
            return;

        gear.EnsureGearContainerResolved();
        TryEquipFace(gear, raceId, appearance.FaceByte);
        gear.EquipAppearanceHair(
            Models,
            raceId,
            appearance.HairStyleByte,
            appearance.HairColorByte);
    }

    public bool TryEquipFace(UserGear gear, CharacterRaceAnimation raceId, byte faceIndex)
    {
        if (gear == null || Models == null)
            return false;

        GameObject source = Models.GetFace(raceId, faceIndex);
        if (source == null)
            return false;

        gear.EnsureGearContainerResolved();
        GameObject face = SpawnPiece(source, gear.GearContainerTransform);
        if (face == null)
            return false;

        gear.EquipFace(face);
        return true;
    }

    static Transform ResolveModelContainer(GameObject entity, EntityType entityType)
    {
        if (entity == null)
            return null;
        // Same rule as UserGear: never parent face/hair under the anim root or an arbitrary first child.
        return UserGear.ResolveGearContainerTransform(entity.transform);
    }

    static GameObject SpawnPiece(GameObject source, Transform parent)
    {
        if (source == null || parent == null)
            return null;
        return Instantiate(source, parent, false);
    }
}
