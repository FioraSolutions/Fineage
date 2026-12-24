using VContainer;

public static partial class TablePacketServices
{
    public static void Bind(
        ItemTable items = null,
        ItemNameTable itemNames = null,
        ArmorgrpTable armorGrps = null,
        EtcItemgrpTable etcItemGrps = null,
        WeapongrpTable weaponGrps = null,
        NpcDecoEffectsTable npcDecoEffects = null,
        NpcgrpTable npcGrps = null,
        NpcNameTable npcNames = null,
        QuestNameTable questNames = null,
        RecipeTable recipes = null,
        ActionNameTable actionNames = null,
        AnimLeghtTable animLengths = null,
        SysStringTable sysStrings = null,
        SkillNameTable skillNames = null,
        SkillgrpTable skillGrps = null,
        MobSkillAnimgrpTable mobSkillAnimGrps = null,
        AnimTweenTable animTweens = null,
        EnterEventTable enterEvents = null,
        ModelTable models = null,
        LogongrpTable logonGrps = null,
        SystemMessageTable systemMessages = null,
        WeaponShotTable weaponShots = null,
        KeyImageTable keyImages = null)
    {
        if (items != null)
        {
            _items = items;
            _itemsEditModeOverride = false;
        }
        if (itemNames != null)
            _itemNames = itemNames;
        if (armorGrps != null)
            _armorGrps = armorGrps;
        if (etcItemGrps != null)
            _etcItemGrps = etcItemGrps;
        if (weaponGrps != null)
            _weaponGrps = weaponGrps;
        if (npcDecoEffects != null)
            _npcDecoEffects = npcDecoEffects;
        if (npcGrps != null)
            _npcGrps = npcGrps;
        if (npcNames != null)
            _npcNames = npcNames;
        if (questNames != null)
            _questNames = questNames;
        if (recipes != null)
            _recipes = recipes;
        if (actionNames != null)
            _actionNames = actionNames;
        if (animLengths != null)
            _animLengths = animLengths;
        if (sysStrings != null)
            _sysStrings = sysStrings;
        if (skillNames != null)
            _skillNames = skillNames;
        if (skillGrps != null)
            _skillGrps = skillGrps;
        if (mobSkillAnimGrps != null)
            _mobSkillAnimGrps = mobSkillAnimGrps;
        if (animTweens != null)
            _animTweens = animTweens;
        if (enterEvents != null)
            _enterEvents = enterEvents;
        if (models != null)
            _models = models;
        if (logonGrps != null)
            _logonGrps = logonGrps;
        if (systemMessages != null)
            _systemMessages = systemMessages;
        if (weaponShots != null)
            _weaponShots = weaponShots;
        if (keyImages != null)
            _keyImages = keyImages;
    }

    /// <summary>EditMode: override <see cref="Items"/> for tests (including null).</summary>
    public static void OverrideItemsForEditModeTests(ItemTable items)
    {
        _items = items;
        _itemsEditModeOverride = true;
    }

    /// <summary>EditMode: clear test override and restore injected binding (legacy fallback when null).</summary>
    public static void RestoreItemsForEditModeTests(ItemTable previous)
    {
        _items = previous;
        _itemsEditModeOverride = false;
    }

    /// <summary>EditMode: restore <see cref="Models"/> after a test override (including null).</summary>
    public static void RestoreModelsBinding(ModelTable previous)
    {
        _models = previous;
    }

#if UNITY_EDITOR
    /// <summary>EditMode harness: read bindings without <see cref="NpcgrpTable.Instance"/> fallback.</summary>
    public static NpcgrpTable EditorNpcGrpsBinding => _npcGrps;

    /// <inheritdoc cref="EditorNpcGrpsBinding"/>
    public static NpcDecoEffectsTable EditorNpcDecoEffectsBinding => _npcDecoEffects;

    /// <inheritdoc cref="EditorNpcGrpsBinding"/>
    public static NpcNameTable EditorNpcNamesBinding => _npcNames;

    /// <summary>EditMode harness: restore NPC meta table overrides (including null).</summary>
    public static void RestoreNpcMetaBindings(
        NpcgrpTable npcGrps,
        NpcDecoEffectsTable npcDecoEffects,
        NpcNameTable npcNames)
    {
        _npcGrps = npcGrps;
        _npcDecoEffects = npcDecoEffects;
        _npcNames = npcNames;
    }
#endif

}
