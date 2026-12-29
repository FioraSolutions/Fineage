using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

/// <summary>
/// #3012 PlayMode — face paperdoll must not coexist across <see cref="UserGear.EquipFace"/>
/// and must stay on <c>Bip01_head</c> while idle animation advances.
/// </summary>
public sealed class CharCreateFaceSwap3012PlayModeTests
{
    const float MaxHeadFaceVertexDistanceMeters = 0.22f;
    const int AnimatedSampleFrames = 24;

    ModelTable _models;
    ModelTable _savedModelsBinding;
    GameObject _builderHost;
    CharacterBuilder _builder;
    IObjectResolver _builderResolver;

    [SetUp]
    public void SetUpModels()
    {
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);
        ObjectPoolPacketServices.Bind(pool: null);

        _builderHost = new GameObject("character-builder-3012");
        _builder = _builderHost.AddComponent<CharacterBuilder>();

        var builderContainer = new ContainerBuilder();
        builderContainer.RegisterInstance(_models);
        builderContainer.RegisterComponent(_builder);
        _builderResolver = builderContainer.Build();
        _builderResolver.Inject(_builder);
    }

    [TearDown]
    public void TearDownModels()
    {
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        ObjectPoolPacketServices.Bind(pool: null);
        if (_builderResolver != null)
            _builderResolver.Dispose();
        if (_builderHost != null)
            UnityEngine.Object.DestroyImmediate(_builderHost);
    }

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator MFighter_same_frame_face_swap_keeps_single_paperdoll_root()
    {
        yield return RunSameFrameFaceRootTest(CharacterRaceAnimation.MFighter);
    }

    [UnityTest]
    public IEnumerator MOrc_same_frame_face_swap_keeps_single_paperdoll_root()
    {
        yield return RunSameFrameFaceRootTest(CharacterRaceAnimation.MOrc);
    }

    [UnityTest]
    public IEnumerator FDwarf_same_frame_face_swap_keeps_single_paperdoll_root()
    {
        yield return RunSameFrameFaceRootTest(CharacterRaceAnimation.FDwarf);
    }

    [UnityTest]
    public IEnumerator FElf_same_frame_face_swap_keeps_single_paperdoll_root()
    {
        yield return RunSameFrameFaceRootTest(CharacterRaceAnimation.FElf);
    }

    [UnityTest]
    public IEnumerator MFighter_face_stays_on_head_while_idle_animating()
    {
        yield return RunAnimatedFaceAttachmentTest(CharacterRaceAnimation.MFighter);
    }

    [UnityTest]
    public IEnumerator MOrc_face_stays_on_head_while_idle_animating()
    {
        yield return RunAnimatedFaceAttachmentTest(CharacterRaceAnimation.MOrc);
    }

    [UnityTest]
    public IEnumerator FDwarf_face_stays_on_head_while_idle_animating()
    {
        yield return RunAnimatedFaceAttachmentTest(CharacterRaceAnimation.FDwarf);
    }

    [UnityTest]
    public IEnumerator FElf_face_stays_on_head_while_idle_animating()
    {
        yield return RunAnimatedFaceAttachmentTest(CharacterRaceAnimation.FElf);
    }

    [UnityTest]
    public IEnumerator MFighter_twenty_face_swaps_do_not_accumulate_synthesized_bones()
    {
        yield return RunSynthesizedBoneStabilityTest(CharacterRaceAnimation.MFighter);
    }

    [UnityTest]
    public IEnumerator MOrc_twenty_face_swaps_do_not_accumulate_synthesized_bones()
    {
        yield return RunSynthesizedBoneStabilityTest(CharacterRaceAnimation.MOrc);
    }

    [UnityTest]
    public IEnumerator Hair_then_face_then_hair_sequence_stays_stable()
    {
        GameObject actor = null;
        try
        {
            actor = SpawnLobbyPawn(CharacterRaceAnimation.MFighter);
            UserGear gear = actor.GetComponent<UserGear>();
            yield return null;

            gear.EquipAppearanceHair(_models, CharacterRaceAnimation.MFighter, hairStyle: 1, hairColor: 2);
            Assert.AreEqual(1, CountFacePaperdollRoots(gear), "single face after hair");
            CycleFaces(_builder, gear, CharacterRaceAnimation.MFighter, 0, 1, 2);

            gear.EquipAppearanceHair(_models, CharacterRaceAnimation.MFighter, hairStyle: 2, hairColor: 0);
            Assert.AreEqual(1, CountFacePaperdollRoots(gear));
            yield return RunAnimatedFaceAttachmentOnActor(actor, CharacterRaceAnimation.MFighter);
        }
        finally
        {
            if (actor != null)
                UnityEngine.Object.Destroy(actor);
        }
    }

    [UnityTest]
    public IEnumerator Race_change_then_face_swap_on_second_pawn_with_first_still_visible()
    {
        GameObject fighter = null;
        GameObject elf = null;
        try
        {
            fighter = SpawnLobbyPawn(CharacterRaceAnimation.MFighter);
            UserGear fighterGear = fighter.GetComponent<UserGear>();
            CycleFaces(_builder, fighterGear, CharacterRaceAnimation.MFighter, 0, 2);
            yield return null;

            elf = SpawnLobbyPawn(CharacterRaceAnimation.FElf);
            UserGear elfGear = elf.GetComponent<UserGear>();
            elf.transform.position = fighter.transform.position + Vector3.right * 2f;
            CycleFaces(_builder, elfGear, CharacterRaceAnimation.FElf, 1, 0);
            yield return null;

            Assert.AreEqual(1, CountFacePaperdollRoots(fighterGear), "first pawn face count");
            Assert.AreEqual(1, CountFacePaperdollRoots(elfGear), "second pawn face count");
            yield return RunAnimatedFaceAttachmentOnActor(fighter, CharacterRaceAnimation.MFighter);
            yield return RunAnimatedFaceAttachmentOnActor(elf, CharacterRaceAnimation.FElf);
        }
        finally
        {
            if (elf != null)
                UnityEngine.Object.Destroy(elf);
            if (fighter != null)
                UnityEngine.Object.Destroy(fighter);
        }
    }

    IEnumerator RunSameFrameFaceRootTest(CharacterRaceAnimation race)
    {
        GameObject actor = null;
        try
        {
            actor = SpawnLobbyPawn(race);
            UserGear gear = actor.GetComponent<UserGear>();
            yield return null;

            Assert.IsTrue(_builder.TryEquipFace(gear, race, 0));
            Assert.AreEqual(1, CountFacePaperdollRoots(gear));

            Assert.IsTrue(_builder.TryEquipFace(gear, race, 1));
            Assert.AreEqual(
                1,
                CountFacePaperdollRoots(gear),
                "old face must be destroyed before SyncMesh on the same frame");
        }
        finally
        {
            if (actor != null)
                UnityEngine.Object.Destroy(actor);
        }
    }

    IEnumerator RunAnimatedFaceAttachmentTest(CharacterRaceAnimation race)
    {
        GameObject actor = null;
        try
        {
            actor = SpawnLobbyPawn(race);
            CycleFaces(_builder, actor.GetComponent<UserGear>(), race, 0, 1, 2, 0);
            yield return RunAnimatedFaceAttachmentOnActor(actor, race);
        }
        finally
        {
            if (actor != null)
                UnityEngine.Object.Destroy(actor);
        }
    }

    IEnumerator RunAnimatedFaceAttachmentOnActor(GameObject actor, CharacterRaceAnimation race)
    {
        Animator animator = EnsureWaitAnimator(actor, race);
        Transform head = actor.transform.FindRecursive("Bip01_head");
        Assert.IsNotNull(head, "Bip01_head missing on " + race);
        SkinnedMeshRenderer faceSmr = FindFaceRenderer(actor.GetComponent<UserGear>());
        Assert.IsNotNull(faceSmr, "face SMR missing on " + race);

        for (int frame = 0; frame < AnimatedSampleFrames; frame++)
        {
            animator.Update(0.016f);
            float maxDist = MaxFaceVertexHeadDistance(faceSmr, head);
            Assert.LessOrEqual(
                maxDist,
                MaxHeadFaceVertexDistanceMeters,
                race + " frame " + frame + " face slid away from head (max vertex distance " + maxDist + "m)");
            yield return null;
        }
    }

    IEnumerator RunSynthesizedBoneStabilityTest(CharacterRaceAnimation race)
    {
        GameObject actor = null;
        try
        {
            actor = SpawnLobbyPawn(race);
            UserGear gear = actor.GetComponent<UserGear>();
            SkinnedMeshSync sync = actor.GetComponentInChildren<SkinnedMeshSync>(true);
            Assert.IsNotNull(sync);

            CycleFaces(_builder, gear, race, 0);
            yield return null;
            int baseline = GetSynthesizedPartBoneCount(sync);

            for (int i = 0; i < 20; i++)
            {
                byte face = (byte)(i % 3);
                Assert.IsTrue(_builder.TryEquipFace(gear, race, face));
                yield return null;
            }

            Assert.AreEqual(
                baseline,
                GetSynthesizedPartBoneCount(sync),
                "synthesized part bones must not accumulate across face swaps");
        }
        finally
        {
            if (actor != null)
                UnityEngine.Object.Destroy(actor);
        }
    }

    GameObject SpawnLobbyPawn(CharacterRaceAnimation race)
    {
        var appearance = new PlayerAppearance { Face = 0, HairStyle = 0, HairColor = 0 };
        GameObject entity = _builder.BuildCharacterBaseInterlude(race, appearance, EntityType.Pawn);
        Assert.IsNotNull(entity, "container missing for " + race);

        UserGear gear = entity.GetComponent<UserGear>();
        Assert.IsNotNull(gear);
        gear.Initialize(-1, race);
        _builder.AttachFaceAndHair(gear, race, appearance);
        gear.SyncSkinnedMeshes();

        entity.SetActive(true);
        entity.transform.position = Vector3.zero;
        return entity;
    }

    static void CycleFaces(CharacterBuilder builder, UserGear gear, CharacterRaceAnimation race, params byte[] faces)
    {
        for (int i = 0; i < faces.Length; i++)
            Assert.IsTrue(builder.TryEquipFace(gear, race, faces[i]));
    }

    static Animator EnsureWaitAnimator(GameObject actor, CharacterRaceAnimation race)
    {
        Animator animator = actor.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = actor.AddComponent<Animator>();

        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + race + ".overrideController");
        Assert.IsNotNull(source, "missing player override for " + race);
        animator.runtimeAnimatorController = UnityEngine.Object.Instantiate(source);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;

        int waitHash = Animator.StringToHash("WAIT");
        if (animator.HasState(0, waitHash))
            animator.Play(waitHash, 0, 0.35f);
        else
            animator.Play(0, 0, 0.35f);
        animator.Update(0f);
        return animator;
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
            if (name.IndexOf("_f_", StringComparison.OrdinalIgnoreCase) >= 0
                || name.EndsWith("_f", StringComparison.OrdinalIgnoreCase))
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
            SkinnedMeshRenderer smr = smrs[i];
            if (smr != null && smr.enabled)
                return smr;
        }

        return null;
    }

    static float MaxFaceVertexHeadDistance(SkinnedMeshRenderer faceSmr, Transform head)
    {
        var baked = new Mesh();
        try
        {
            faceSmr.BakeMesh(baked);
            Vector3[] verts = baked.vertices;
            Matrix4x4 toWorld = faceSmr.localToWorldMatrix;
            Vector3 headPos = head.position;
            float max = 0f;
            for (int i = 0; i < verts.Length; i++)
            {
                float d = Vector3.Distance(toWorld.MultiplyPoint3x4(verts[i]), headPos);
                if (d > max)
                    max = d;
            }

            return max;
        }
        finally
        {
            UnityEngine.Object.Destroy(baked);
        }
    }

    static int GetSynthesizedPartBoneCount(SkinnedMeshSync sync)
    {
        FieldInfo field = typeof(SkinnedMeshSync).GetField(
            "_synthesizedPartBones",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "SkinnedMeshSync._synthesizedPartBones");
        var bones = (List<Transform>)field.GetValue(sync);
        return bones?.Count ?? 0;
    }
}