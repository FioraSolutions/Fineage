using NUnit.Framework;
using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// Refs #933 — char-create gallery pawns use the Interlude mesh path; every race×class×sex slot
/// (logongrp 8–25) must spawn and accept face/hair rebuild (incl. Elf fighter female / FElf).
/// </summary>
public sealed class CharCreateGalleryPawn933EditModeTests
{
    public readonly struct Selection
    {
        public readonly string Race;
        public readonly string PawnClass;
        public readonly string Gender;
        public readonly int Index;
        public readonly CharacterRaceAnimation Body;

        public Selection(string race, string pawnClass, string gender, int index, CharacterRaceAnimation body)
        {
            Race = race;
            PawnClass = pawnClass;
            Gender = gender;
            Index = index;
            Body = body;
        }

        public override string ToString() => Race + " " + PawnClass + " " + Gender + " #" + Index;
    }

    static readonly Selection[] AllSelections =
    {
        new Selection("Human", "Fighter", "Male", 8, CharacterRaceAnimation.MFighter),
        new Selection("Human", "Fighter", "Female", 9, CharacterRaceAnimation.FFighter),
        new Selection("Human", "Mystic", "Male", 10, CharacterRaceAnimation.MMagic),
        new Selection("Human", "Mystic", "Female", 11, CharacterRaceAnimation.FMagic),
        new Selection("Elf", "Fighter", "Male", 12, CharacterRaceAnimation.MElf),
        new Selection("Elf", "Fighter", "Female", 13, CharacterRaceAnimation.FElf),
        new Selection("Elf", "Mystic", "Male", 14, CharacterRaceAnimation.MElf),
        new Selection("Elf", "Mystic", "Female", 15, CharacterRaceAnimation.FElf),
        new Selection("Dark Elf", "Fighter", "Male", 16, CharacterRaceAnimation.MDarkElf),
        new Selection("Dark Elf", "Fighter", "Female", 17, CharacterRaceAnimation.FDarkElf),
        new Selection("Dark Elf", "Mystic", "Male", 18, CharacterRaceAnimation.MDarkElf),
        new Selection("Dark Elf", "Mystic", "Female", 19, CharacterRaceAnimation.FDarkElf),
        new Selection("Orc", "Fighter", "Male", 20, CharacterRaceAnimation.MOrc),
        new Selection("Orc", "Fighter", "Female", 21, CharacterRaceAnimation.FOrc),
        new Selection("Orc", "Mystic", "Male", 22, CharacterRaceAnimation.MShaman),
        new Selection("Orc", "Mystic", "Female", 23, CharacterRaceAnimation.FShaman),
        new Selection("Dwarf", "Fighter", "Male", 24, CharacterRaceAnimation.MDwarf),
        new Selection("Dwarf", "Fighter", "Female", 25, CharacterRaceAnimation.FDwarf),
    };

    LogongrpTable _logon;
    ModelTable _models;
    ModelTable _savedModelsBinding;
    GameObject _builderHost;
    CharacterBuilder _builder;
    IObjectResolver _builderResolver;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _logon = new LogongrpTable();
        _logon.Initialize();
        LogongrpTable.Bind(_logon);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        LogongrpTable.Unbind();
    }

    [SetUp]
    public void SetUp()
    {
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);
        ObjectPoolPacketServices.Bind(pool: null);

        _builderHost = new GameObject("char-create-gallery-933");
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

    [TestCaseSource(nameof(AllSelections))]
    public void TryPawnIndex_agrees_with_shipped_logongrp_raceId(Selection selection)
    {
        Assert.IsTrue(
            LobbyCharCreateStageCatalog.TryPawnIndex(selection.Race, selection.PawnClass, selection.Gender, out int index));
        Assert.AreEqual(selection.Index, index);
        Assert.Greater(_logon.LogonGrps.Count, selection.Index);
        Assert.AreEqual(selection.Body, _logon.LogonGrps[selection.Index].RaceId);
    }

    [TestCaseSource(nameof(AllSelections))]
    public void CreatePawnInterlude_attaches_face_to_head_bone(Selection selection)
    {
        PlayerAppearance appearance = new PlayerAppearance { Face = 0, HairStyle = 0, HairColor = 0 };
        GameObject entity = BuildCharCreatePawn(selection.Body, appearance);
        Assert.IsNotNull(entity, "CreatePawnInterlude returned null for " + selection);

        UserGear gear = entity.GetComponent<UserGear>();
        Assert.IsNotNull(gear);
        gear.Initialize(-1, selection.Body);
        _builder.AttachFaceAndHair(gear, selection.Body, appearance);
        gear.SyncSkinnedMeshes();

        try
        {
            Assert.IsTrue(_builder.TryEquipFace(gear, selection.Body, 1));
            SkinnedMeshRenderer faceSmr = FindEnabledFaceRenderer(gear);
            Assert.IsNotNull(faceSmr, selection + " face SMR missing after TryEquipFace");
            Transform head = entity.transform.FindRecursive("Bip01_head");
            Assert.IsNotNull(head, selection + " missing Bip01_head");
            Assert.AreSame(head, faceSmr.rootBone);
        }
        finally
        {
            Object.DestroyImmediate(entity);
        }
    }

    [Test]
    public void Elf_fighter_female_face_rebuild_uses_FElf_body_profile()
    {
        Selection elfFighterFemale = AllSelections[5];
        Assert.AreEqual(13, elfFighterFemale.Index);
        Assert.AreEqual(CharacterRaceAnimation.FElf, elfFighterFemale.Body);
        CreatePawnInterlude_attaches_face_to_head_bone(elfFighterFemale);
    }

    GameObject BuildCharCreatePawn(CharacterRaceAnimation raceId, PlayerAppearance appearance)
    {
        GameObject pawnObject = _builder.BuildCharacterBaseInterlude(raceId, appearance, EntityType.Pawn);
        if (pawnObject == null)
            return null;

        UserGear gear = pawnObject.GetComponent<UserGear>();
        if (gear == null)
            return pawnObject;

        try
        {
            gear.Initialize(-1, raceId);
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
            Object.DestroyImmediate(pawnObject);
            return null;
        }

        try
        {
            CharacterDefaultEquipment.EquipStarterGear(gear, appearance);
            _builder.AttachFaceAndHair(gear, raceId, appearance);
        }
        catch (System.Exception ex)
        {
            Debug.LogException(ex);
            Object.DestroyImmediate(pawnObject);
            return null;
        }

        return pawnObject;
    }

    static SkinnedMeshRenderer FindEnabledFaceRenderer(UserGear gear)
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