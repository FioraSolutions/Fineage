using UnityEngine;

public partial class UserGear : Gear
{
    protected override float WeaponWorldScale => WeaponAttachApplicator.GetRaceWeaponScale(_raceId);

    public override void Initialize(int ownderId, CharacterRaceAnimation raceId)
    {
        base.Initialize(ownderId, raceId);

        // Prefer the `model` child (lobby pawns / rebuilt race prefabs). Never parent gear
        // under the anim root itself — that hides SMRs from SkinnedMeshSync sibling scan.
        _container = ResolveGearContainer();

        if (_armorDresser == null)
        {
            _armorDresser = new CharacterArmorDresser(_container.transform);
            _armorDresser.OnDestroyGameObject += OnDestroyGameObject;
            _armorDresser.OnSyncMesh += OnSyncMesh;
        }

        // Anim + SkinnedMeshSync sit under model; resolve from the pawn root.
        _skinnedMeshSync = GetComponentInChildren<SkinnedMeshSync>(true);
    }

    GameObject ResolveGearContainer()
    {
        Transform model = transform.Find(ModelChildName);
        if (model != null)
            return model.gameObject;

        return gameObject;
    }

    /// <summary>Same transform as <see cref="UserGear.Initialize"/> will use for face/hair paperdoll.</summary>
    public static Transform ResolveGearContainerTransform(Transform actorRoot)
    {
        if (actorRoot == null)
            throw new System.ArgumentNullException(nameof(actorRoot));
        Transform model = actorRoot.Find(ModelChildName);
        return model != null ? model : actorRoot;
    }

    public void EnsureGearContainerResolved()
    {
        if (_container == null)
            _container = ResolveGearContainer();
    }

    public Transform GearContainerTransform
    {
        get
        {
            EnsureGearContainerResolved();
            return _container.transform;
        }
    }

    public void SyncSkinnedMeshes()
    {
        if (_skinnedMeshSync == null)
            _skinnedMeshSync = GetComponentInChildren<SkinnedMeshSync>(true);
        _skinnedMeshSync?.SyncMesh();
    }

    public void UnequipArmor(int itemId, ItemSlot slot)
    {
        if (ArmorBodySlots.IsAccessory(slot))
        {
            _armorDresser?.UnequipAccessory(slot, itemId);
            return;
        }

        int race = (int)_raceId;
        GetDefaultGoWithArmorModel(slot, out Armor[] defaultArmor, out GameObject[] listArmorPiece , (int)_raceId);

        if (listArmorPiece != null && listArmorPiece.Length > 0)
        {
            _armorDresser.UnequipArmorPiece(slot, itemId, defaultArmor, listArmorPiece);
        }

    }

    protected override bool TryGetEquippedGloveMeshKey(out string meshKey)
    {
        if (_armorDresser != null && _armorDresser.TryGetWornGloveMeshKey(out meshKey))
            return true;
        return TryResolveRaceDefaultGloveMeshKey(out meshKey);
    }

    public void EquipArmor(int itemId, ItemSlot slot)
    {
        Armor armor = TablePacketServices.Items.GetArmor(itemId);
        if (armor == null)
        {
            if (ArmorBodySlots.IsAccessory(slot))
            {
                _armorDresser?.ClearAccessory(slot);
                if (itemId != 0)
                    EquipmentMeshLog.OnceAccessoryMissing(itemId, slot, _raceId, null, null, "armor_not_in_item_table");
                InvalidateAnimNotifyRendererCacheAfterGearChange();
                return;
            }

            // Unknown paperdoll id → naked for that slot (avoid gingerbread torso).
            if (itemId != 0)
                ResetSlotToNaked(slot, itemId);
            return;
        }

        ItemSlot slotArmor = ResolveEquipSlot(armor, slot);
        if (_armorDresser.IsArmorEquipped(armor, slotArmor))
            return;

        ArmorVisual visual = ArmorVisuals.Resolve(armor, _raceId);
        if (visual.IsMissing)
        {
            if (ArmorBodySlots.IsAccessory(slotArmor))
            {
                _armorDresser.ClearAccessory(slotArmor);
                LogMissingAccessoryVisual(armor, slotArmor, visual.MissingReason);
                return;
            }

            ResetSlotToNaked(slotArmor, itemId);
            return;
        }

        if (ArmorBodySlots.IsAccessory(visual.Slot))
            ApplyAccessoryArmor(visual);
        else if (visual.Slot == ItemSlot.fullarmor)
            ApplyFullArmor(visual);
        else
            ApplySingleArmor(visual);
    }
}
