using NUnit.Framework;
using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// #3012 EditMode — paperdoll destroy helper and single-face invariant without PlayMode.
/// </summary>
public sealed class CharCreateFaceSwap3012EditModeTests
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
        ObjectPoolPacketServices.Bind(pool: null);

        _builderHost = new GameObject("character-builder-3012-edit");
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

    [TestCase(CharacterRaceAnimation.MFighter)]
    [TestCase(CharacterRaceAnimation.MOrc)]
    [TestCase(CharacterRaceAnimation.FDwarf)]
    [TestCase(CharacterRaceAnimation.FElf)]
    public void EquipFace_cycles_leave_one_face_root_and_bound_head(CharacterRaceAnimation race)
    {
        PlayerAppearance appearance = new PlayerAppearance { Face = 0, HairStyle = 0, HairColor = 0 };
        GameObject entity = _builder.BuildCharacterBaseInterlude(race, appearance, EntityType.Pawn);
        Assert.IsNotNull(entity);

        UserGear gear = entity.GetComponent<UserGear>();
        gear.Initialize(-1, race);
        _builder.AttachFaceAndHair(gear, race, appearance);
        gear.SyncSkinnedMeshes();

        try
        {
            for (byte face = 0; face < 3; face++)
            {
                Assert.IsTrue(_builder.TryEquipFace(gear, race, face));
                Assert.AreEqual(1, CountFacePaperdollRoots(gear));
                SkinnedMeshRenderer faceSmr = FindFaceRenderer(gear);
                Assert.IsNotNull(faceSmr);
                Assert.AreSame(
                    entity.transform.FindRecursive("Bip01_head"),
                    faceSmr.rootBone);
            }
        }
        finally
        {
            Object.DestroyImmediate(entity);
        }
    }

    static int CountFacePaperdollRoots(UserGear gear)
    {
        Transform container = gear.GearContainerTransform;
        SkinnedMeshSync sync = gear.GetComponentInChildren<SkinnedMeshSync>(true);
        int count = 0;
        for (int i = 0; i < container.childCount; i++)
        {
            Transform child = container.GetChild(i);
            if (sync != null && child == sync.transform)
                continue;
            string name = CharacterHairMeshQuery.StripUnityCloneSuffix(child.name);
            if (name.IndexOf("_f_", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.EndsWith("_f", System.StringComparison.OrdinalIgnoreCase))
                count++;
        }

        return count;
    }

    static SkinnedMeshRenderer FindFaceRenderer(UserGear gear)
    {
        if (gear.Face == null)
            return null;
        SkinnedMeshRenderer[] smrs = gear.Face.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < smrs.Length; i++)
        {
            if (smrs[i] != null && smrs[i].enabled)
                return smrs[i];
        }

        return null;
    }
}