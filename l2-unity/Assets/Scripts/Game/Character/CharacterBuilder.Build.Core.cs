using System;
using UnityEngine;
using VContainer;

public partial class CharacterBuilder : MonoBehaviour
{
    void Awake() {
        if (_instance == null) {
            _instance = this;
            CharacterPacketServices.Bind(builder: this);
        } else if (_instance != this) {
            Destroy(this);
        }
    }

    public GameObject BuildCharacterBase(CharacterRaceAnimation raceId, PlayerAppearance appearance, EntityType entityType) {
        GameObject prototype = Models.GetContainer(raceId, entityType);
        if (prototype == null) {
            return null;
        }

        bool reused = false;
        GameObject entity = AcquireUserContainer(prototype, entityType, out reused);
        if (entity == null)
            return null;

        UserGear gear = entity.GetComponent<UserGear>();
        PooledUserVisual visual = entity.GetComponent<PooledUserVisual>();
        if (visual == null && entityType == EntityType.User)
            visual = entity.AddComponent<PooledUserVisual>();

        if (reused && visual != null && visual.Built && gear != null)
        {
            // Pooled user: rest cache remains on SkinnedMeshSync from the first container Instantiate (no second capture).
            SpawnFrameBudget.NoteReused();
            ApplyFaceHair(gear, raceId, appearance, visual);
            RecaptureMaterials(entity);
            return entity;
        }

        if (gear != null)
        {
            gear.EnsureGearContainerResolved();
            GameObject face = SpawnPiece(Models.GetFace(raceId, appearance.FaceByte), gear.GearContainerTransform);
            if (face != null)
                gear.EquipFace(face);
            gear.EquipAppearanceHair(
                Models,
                raceId,
                appearance.HairStyleByte,
                appearance.HairColorByte);
        }

        if (visual != null)
            RememberVisual(visual, appearance);

        RecaptureMaterials(entity);
        return entity;
    }
}
