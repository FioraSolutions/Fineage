using VContainer;

public sealed partial class TableInitializer
{
    [Inject] ItemTable _items;
    [Inject] ItemNameTable _itemNames;
    [Inject] ArmorgrpTable _armorGrps;
    [Inject] EtcItemgrpTable _etcItemGrps;
    [Inject] WeapongrpTable _weaponGrps;
    [Inject] NpcDecoEffectsTable _npcDecoEffects;
    [Inject] NpcgrpTable _npcGrps;
    [Inject] NpcNameTable _npcNames;
    [Inject] QuestNameTable _questNames;
    [Inject] RecipeTable _recipes;
    [Inject] ActionNameTable _actionNames;
    [Inject] AnimLeghtTable _animLengths;
    [Inject] SysStringTable _sysStrings;
    [Inject] SkillNameTable _skillNames;
    [Inject] SkillgrpTable _skillGrps;
    [Inject] MobSkillAnimgrpTable _mobSkillAnimGrps;
    [Inject] AnimTweenTable _animTweens;
    [Inject] EnterEventTable _enterEvents;
    [Inject] ModelTable _models;
    [Inject] LogongrpTable _logonGrps;
    [Inject] SystemMessageTable _systemMessages;
    [Inject] IconManager _icons;
}