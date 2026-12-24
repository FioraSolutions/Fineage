/// <summary>Stable ids for <see cref="TableInitializer"/> startup chunks (#2762).</summary>
public static class LoginStartupChunkIds
{
    public const string ItemsInitialize = "items.Initialize";
    public const string ItemNamesInitialize = "itemNames.Initialize";
    public const string ArmorGrpsInitialize = "armorGrps.Initialize";
    public const string EtcItemGrpsInitialize = "etcItemGrps.Initialize";
    public const string WeaponGrpsInitialize = "weaponGrps.Initialize";
    public const string ItemsCacheItems = "items.CacheItems";
    public const string NpcDecoEffectsInitialize = "npcDecoEffects.Initialize";
    public const string NpcGrpsInitialize = "npcGrps.Initialize";
    public const string SkillAnimInitialize = LoginStartupRunner.SkillAnimationInitializeChunkId;
    public const string ModelsBuildNpcMaterialCatalog = "models.BuildNpcMaterialCatalog";
}