using UnityEngine;

public partial class UserGear : Gear
{
    void ApplyFullArmor(ArmorVisual visual)
    {
        Armor armor = visual.Armor;
        GameObject goChest = null;
        GameObject goLegs = null;

        for (int i = 0; i < visual.Parts.Length; i++)
        {
            ArmorVisualPart part = visual.Parts[i];
            GameObject mesh = CreateArmorMesh(part.Mesh, part.Material);
            if (mesh == null)
                continue;

            if (part.PartSlot == ItemSlot.legs)
                goLegs = mesh;
            else
                goChest = mesh;
        }

        if (goChest == null)
        {
            ResetSlotToNaked(ItemSlot.fullarmor, visual.ItemId);
            return;
        }

        _armorDresser.ApplyFullBody(armor, goChest, goLegs);
        InvalidateAnimNotifyRendererCacheAfterGearChange();
    }

    void ApplySingleArmor(ArmorVisual visual)
    {
        if (visual.Parts.Length == 0)
        {
            ResetSlotToNaked(visual.Slot, visual.ItemId);
            return;
        }

        ArmorVisualPart part = visual.Parts[0];
        GameObject armorMesh = CreateArmorMesh(part.Mesh, part.Material);
        if (armorMesh == null)
        {
            ResetSlotToNaked(visual.Slot, visual.ItemId);
            return;
        }

        // Naked chest/legs only needed when replacing a full-body set.
        Armor[] nakedArmor = null;
        GameObject[] nakedMeshes = null;
        if (visual.Slot == ItemSlot.chest || visual.Slot == ItemSlot.legs)
        {
            GetDefaultGoWithArmorModel(
                ItemSlot.fullarmor,
                out nakedArmor,
                out nakedMeshes,
                (int)_raceId);
        }

        _armorDresser.ApplySingle(
            visual.Armor,
            visual.Slot,
            armorMesh,
            nakedArmor,
            nakedMeshes);
        InvalidateAnimNotifyRendererCacheAfterGearChange();
    }

    void ApplyAccessoryArmor(ArmorVisual visual)
    {
        if (visual.Parts.Length == 0)
        {
            _armorDresser.ClearAccessory(visual.Slot);
            LogMissingAccessoryVisual(visual.Armor, visual.Slot, "empty_parts");
            return;
        }

        ArmorVisualPart part = visual.Parts[0];
        GameObject accessoryMesh = CreateArmorMesh(part.Mesh, part.Material);
        if (accessoryMesh == null)
        {
            _armorDresser.ClearAccessory(visual.Slot);
            LogMissingAccessoryVisual(visual.Armor, visual.Slot, "mesh_instantiate_failed");
            return;
        }

        _armorDresser.ApplyAccessory(visual.Armor, visual.Slot, accessoryMesh);
        InvalidateAnimNotifyRendererCacheAfterGearChange();
    }

    void LogMissingAccessoryVisual(Armor armor, ItemSlot slot, string reason)
    {
        int raceIdx = (int)_raceId;
        string model = armor != null && armor.Armorgrp != null && armor.Armorgrp.FirstModel != null && raceIdx < armor.Armorgrp.FirstModel.Length
            ? armor.Armorgrp.FirstModel[raceIdx]
            : null;
        string texture = armor != null && armor.Armorgrp != null && armor.Armorgrp.FirstTexture != null && raceIdx < armor.Armorgrp.FirstTexture.Length
            ? armor.Armorgrp.FirstTexture[raceIdx]
            : null;
        EquipmentMeshLog.OnceAccessoryMissing(armor != null ? armor.Id : 0, slot, _raceId, model, texture, reason);
    }

    void ResetSlotToNaked(ItemSlot slotArmor, int itemId)
    {
        EquipmentMeshLog.Once("armor", itemId);
        GetDefaultGoWithArmorModel(
            slotArmor,
            out Armor[] defaultArmor,
            out GameObject[] listArmorPiece,
            (int)_raceId);
        _armorDresser.ApplyNaked(slotArmor, defaultArmor, listArmorPiece);
        InvalidateAnimNotifyRendererCacheAfterGearChange();
    }
}
