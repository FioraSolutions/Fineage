using System;
using UnityEngine;
using VContainer;

public partial class CharacterBuilder : MonoBehaviour
{
    /// <summary>Single <c>Instantiate</c> entry for actor container prefabs; captures anim rest when the prefab includes <see cref="SkinnedMeshSync"/>.</summary>
    public static GameObject InstantiateActorContainer(GameObject prototype)
    {
        if (prototype == null)
            throw new ArgumentNullException(nameof(prototype));
        GameObject entity = Instantiate(prototype);
        MotionGraphAvatar.EnsureForBarePawn(entity);
        SkinnedMeshSync.CaptureAnimRestOnFreshContainer(entity);
        return entity;
    }

    public static GameObject InstantiateActorContainer(GameObject prototype, Transform parent)
    {
        if (prototype == null)
            throw new ArgumentNullException(nameof(prototype));
        GameObject entity = Instantiate(prototype, parent);
        MotionGraphAvatar.EnsureForBarePawn(entity);
        SkinnedMeshSync.CaptureAnimRestOnFreshContainer(entity);
        return entity;
    }

    GameObject AcquireUserContainer(GameObject prototype, EntityType entityType, out bool reused)
    {
        reused = false;
        if (entityType != EntityType.User)
            return InstantiateActorContainer(prototype);

        IPoolManager pool = ObjectPoolPacketServices.Pool;
        if (pool == null)
            return InstantiateActorContainer(prototype);

        // SpawnFromPool grows by one when the idle queue is empty.
        // Do not AddPrefab first: that Instantiates a spare on every take and cancels prewarm.
        GameObject pooled = pool.SpawnFromPool(ObjectType.User, prototype);
        if (pooled == null)
        {
            pool.AddPrefabToPool(ObjectType.User, prototype, 1);
            pooled = pool.SpawnFromPool(ObjectType.User, prototype);
        }
        if (pooled == null)
            return InstantiateActorContainer(prototype);

        PooledUserVisual visual = pooled.GetComponent<PooledUserVisual>();
        reused = visual != null && visual.Built;
        return pooled;
    }

    static void ApplyFaceHair(
        UserGear gear,
        CharacterRaceAnimation raceId,
        PlayerAppearance appearance,
        PooledUserVisual visual)
    {
        ModelTable models = TablePacketServices.Models;
        bool sameFace = visual.Face == appearance.FaceByte;
        bool sameHair = visual.HairStyle == appearance.HairStyleByte &&
            visual.HairColor == appearance.HairColorByte;
        if (sameFace && sameHair)
            return;

        gear.EnsureGearContainerResolved();

        if (!sameFace)
        {
            GameObject face = SpawnPiece(models.GetFace(raceId, appearance.FaceByte), gear.GearContainerTransform);
            if (face != null)
                gear.EquipFace(face);
        }

        if (!sameHair)
        {
            gear.EquipAppearanceHair(
                models,
                raceId,
                appearance.HairStyleByte,
                appearance.HairColorByte);
        }

        RememberVisual(visual, appearance);
    }

    static void RecaptureMaterials(GameObject entity)
    {
        if (entity == null)
            return;

        PooledInstance pooled = entity.GetComponent<PooledInstance>();
        if (pooled != null)
            pooled.RecaptureSharedMaterials();
    }
}
