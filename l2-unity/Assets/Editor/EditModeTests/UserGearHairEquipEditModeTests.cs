using NUnit.Framework;
using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// #2402 — exactly one active hair draw per equipped style (orc back-only styles must not keep a front cap).
/// </summary>
public sealed class UserGearHairEquipEditModeTests
{
    ModelTable _models;
    ModelTable _savedModelsBinding;
    GameObject _builderHost;
    CharacterBuilder _builder;
    IObjectResolver _builderResolver;

    [SetUp]
    public void SetUp()
    {
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);

        _builderHost = new GameObject("character-builder");
        _builder = _builderHost.AddComponent<CharacterBuilder>();

        var builderContainer = new ContainerBuilder();
        builderContainer.RegisterInstance(_models);
        builderContainer.RegisterComponent(_builder);
        _builderResolver = builderContainer.Build();
        _builderResolver.Inject(_builder);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        ObjectPoolPacketServices.Bind(pool: null);
        if (_builderResolver != null)
            _builderResolver.Dispose();
        if (_builderHost != null)
            Object.DestroyImmediate(_builderHost);
    }

    [TestCase(CharacterRaceAnimation.MOrc, 2, 0, 1)]
    [TestCase(CharacterRaceAnimation.MShaman, 3, 0, 1)]
    [TestCase(CharacterRaceAnimation.FOrc, 4, 0, 1)]
    [TestCase(CharacterRaceAnimation.MFighter, 1, 0, 2)]
    [TestCase(CharacterRaceAnimation.MOrc, 0, 0, 2)]
    public void EquipAppearanceHair_after_full_spawn_has_expected_hair_renderer_count(
        CharacterRaceAnimation race,
        byte hairStyle,
        byte hairColor,
        int expectedHairRenderers)
    {
        PlayerAppearance appearance = new PlayerAppearance
        {
            HairStyle = hairStyle,
            HairColor = hairColor,
            Face = 0,
        };

        GameObject entity = SpawnWithFaceHair(race, appearance, EntityType.Player);
        try
        {
            int count = CharacterHairMeshQuery.CountEnabledHairRenderers(entity);
            Assert.AreEqual(
                expectedHairRenderers,
                count,
                "race=" + race + " style=" + hairStyle + " enabled hair SMR count");

            if (expectedHairRenderers == 1)
            {
                Assert.IsFalse(
                    HasEnabledRendererNamed(entity, "m00_ah"),
                    "back-only style must not keep front hair mesh");
            }
        }
        finally
        {
            Object.DestroyImmediate(entity);
        }
    }

    [Test]
    public void ReEquip_hair_style_does_not_leave_orphan_hair_roots()
    {
        CharacterRaceAnimation race = CharacterRaceAnimation.MOrc;
        PlayerAppearance style0 = new PlayerAppearance { HairStyle = 0, HairColor = 0, Face = 0 };
        PlayerAppearance style2 = new PlayerAppearance { HairStyle = 2, HairColor = 0, Face = 0 };

        GameObject entity = _builder.BuildCharacterBaseInterlude(race, style0, EntityType.Pawn);
        Assert.IsNotNull(entity);

        UserGear gear = entity.GetComponent<UserGear>();
        Assert.IsNotNull(gear);
        gear.Initialize(-1, race);
        _builder.AttachFaceAndHair(gear, race, style0);
        gear.SyncSkinnedMeshes();

        gear.EquipAppearanceHair(_models, race, style2.HairStyleByte, style2.HairColorByte);
        gear.SyncSkinnedMeshes();

        try
        {
            Assert.AreEqual(1, CharacterHairMeshQuery.CountEnabledHairRenderers(entity));
            Assert.AreEqual(1, CountHairPaperdollRoots(gear));
            Assert.IsFalse(HasEnabledRendererNamed(entity, "m00_ah"));
        }
        finally
        {
            Object.DestroyImmediate(entity);
        }
    }

    GameObject SpawnWithFaceHair(
        CharacterRaceAnimation race,
        PlayerAppearance appearance,
        EntityType entityType)
    {
        GameObject entity = _builder.BuildCharacterBaseInterlude(race, appearance, entityType);
        Assert.IsNotNull(entity, "container missing for " + race);

        UserGear gear = entity.GetComponent<UserGear>();
        Assert.IsNotNull(gear);
        gear.Initialize(-1, race);
        _builder.AttachFaceAndHair(gear, race, appearance);
        gear.SyncSkinnedMeshes();
        return entity;
    }

    static int CountHairPaperdollRoots(UserGear gear)
    {
        Transform container = gear.GearContainerTransform;
        int count = 0;
        for (int i = 0; i < container.childCount; i++)
        {
            string name = container.GetChild(i).name;
            if (name.IndexOf("_h_", System.StringComparison.Ordinal) >= 0
                && (name.EndsWith("_ah") || name.EndsWith("_bh")))
                count++;
        }

        return count;
    }

    static bool HasEnabledRendererNamed(GameObject actorRoot, string fragment)
    {
        SkinnedMeshRenderer[] renderers = actorRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer smr = renderers[i];
            if (smr == null || !smr.enabled)
                continue;
            if (smr.name.IndexOf(fragment, System.StringComparison.OrdinalIgnoreCase) >= 0
                && CharacterHairMeshQuery.IsHairSkinnedMeshName(smr.name))
                return true;
        }

        return false;
    }
}