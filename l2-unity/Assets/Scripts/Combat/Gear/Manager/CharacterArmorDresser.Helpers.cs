using System;
using UnityEngine;

public sealed partial class CharacterArmorDresser
{
    public bool TryGetWornGloveMeshKey(out string meshKey)
    {
        meshKey = null;
        if (_gloves.Mesh == null)
            return false;
        meshKey = GloveEHandSocketMetadata.CanonicalMeshKey(_gloves.Mesh.name);
        return !string.IsNullOrEmpty(meshKey);
    }

    public void ApplySingle(
        Armor armor,
        ItemSlot slot,
        GameObject mesh,
        Armor[] nakedArmor,
        GameObject[] nakedMeshes)
    {
        if (armor == null || mesh == null)
            return;

        slot = ArmorBodySlots.Normalize(slot);
        if (!IsSingleRegion(slot))
            return;

        if (IsArmorEquipped(armor, slot))
            return;

        if ((slot == ItemSlot.chest || slot == ItemSlot.legs) && _fullBody)
            BreakFullBodyForSingle(slot, nakedArmor, nakedMeshes);
        else
            DiscardMeshes(nakedMeshes);

        ReplaceRegion(slot, armor, mesh);
        Sync();
    }

    public void ApplyFullBody(Armor armor, GameObject chestMesh, GameObject legsMesh)
    {
        if (armor == null || chestMesh == null)
            return;

        if (IsArmorEquipped(armor, ItemSlot.fullarmor))
            return;

        ClearRegion(ItemSlot.chest);
        ClearRegion(ItemSlot.legs);

        Parent(chestMesh);
        _chest = new Worn { Armor = armor, Mesh = chestMesh };
        chestMesh.SetActive(true);

        if (legsMesh != null)
        {
            Parent(legsMesh);
            _legs = new Worn { Armor = armor, Mesh = legsMesh };
            legsMesh.SetActive(true);
        }
        else
        {
            _legs = default;
        }

        _fullBody = true;
        Sync();
    }

    public void ApplyNaked(ItemSlot slot, Armor[] nakedArmor, GameObject[] nakedMeshes)
    {
        slot = ArmorBodySlots.Normalize(slot);

        if (slot == ItemSlot.fullarmor)
        {
            ApplyNakedPair(nakedArmor, nakedMeshes);
            return;
        }

        if (!IsSingleRegion(slot))
            return;

        if (nakedArmor != null && nakedArmor.Length > 0 &&
            IsArmorEquipped(nakedArmor[0], slot))
            return;

        if (nakedMeshes != null && nakedMeshes.Length > 0 && nakedMeshes[0] != null &&
            nakedArmor != null && nakedArmor.Length > 0 && nakedArmor[0] != null)
        {
            ReplaceRegion(slot, nakedArmor[0], nakedMeshes[0]);
            Sync();
            return;
        }

        ClearRegion(slot);
        if (slot == ItemSlot.chest || slot == ItemSlot.legs)
            _fullBody = false;
        Sync();
    }

    public void ApplyAccessory(Armor armor, ItemSlot slot, GameObject mesh)
    {
        if (armor == null || mesh == null)
            return;
        if (!ArmorBodySlots.IsAccessory(slot))
            return;
        if (IsArmorEquipped(armor, slot))
            return;

        if (slot == ItemSlot.hairall)
        {
            ClearRegion(ItemSlot.hat1);
            ClearRegion(ItemSlot.hat2);
            Parent(mesh);
            mesh.SetActive(true);
            _hat1 = new Worn { Armor = armor, Mesh = mesh };
            _hat2 = default;
            _hairAll = true;
            Sync();
            return;
        }

        if (_hairAll)
        {
            ClearRegion(ItemSlot.hat1);
            ClearRegion(ItemSlot.hat2);
            _hairAll = false;
        }

        ReplaceRegion(slot, armor, mesh);
        Sync();
    }

    public void UnequipAccessory(ItemSlot slot, int unequipId)
    {
        if (!ArmorBodySlots.IsAccessory(slot))
            return;

        if (slot == ItemSlot.hairall)
        {
            if (!_hairAll || _hat1.Armor == null || _hat1.Armor.Id != unequipId)
                return;
            ClearRegion(ItemSlot.hat1);
            ClearRegion(ItemSlot.hat2);
            _hairAll = false;
            Sync();
            return;
        }

        Worn worn = GetRegion(slot);
        if (worn.Armor == null || worn.Armor.Id != unequipId)
            return;

        ClearRegion(slot);
        if (slot == ItemSlot.hat1 || slot == ItemSlot.hat2)
            _hairAll = false;
        Sync();
    }

    public void ClearAccessory(ItemSlot slot)
    {
        if (!ArmorBodySlots.IsAccessory(slot))
            return;

        if (slot == ItemSlot.hairall)
        {
            if (_hat1.Mesh == null && _hat2.Mesh == null && !_hairAll)
                return;
            ClearRegion(ItemSlot.hat1);
            ClearRegion(ItemSlot.hat2);
            _hairAll = false;
            Sync();
            return;
        }

        if (_hairAll)
        {
            ClearRegion(ItemSlot.hat1);
            ClearRegion(ItemSlot.hat2);
            _hairAll = false;
            Sync();
            return;
        }

        if (GetRegion(slot).Mesh == null)
            return;
        ClearRegion(slot);
        Sync();
    }

    public GameObject GetWornAccessoryMesh(ItemSlot slot)
    {
        if (slot == ItemSlot.hairall)
            return _hairAll ? _hat1.Mesh : null;
        if (slot == ItemSlot.hat1)
            return _hat1.Mesh;
        if (slot == ItemSlot.hat2)
            return _hat2.Mesh;
        return null;
    }

    public void ForEachWorn(System.Action<ItemSlot, Armor, GameObject> visit)
    {
        if (visit == null)
            return;
        VisitWorn(ItemSlot.chest, _chest, visit);
        VisitWorn(ItemSlot.legs, _legs, visit);
        VisitWorn(ItemSlot.gloves, _gloves, visit);
        VisitWorn(ItemSlot.feet, _feet, visit);
    }

    static void VisitWorn(ItemSlot slot, Worn worn, System.Action<ItemSlot, Armor, GameObject> visit)
    {
        if (worn.Mesh != null)
            visit(slot, worn.Armor, worn.Mesh);
    }

}
