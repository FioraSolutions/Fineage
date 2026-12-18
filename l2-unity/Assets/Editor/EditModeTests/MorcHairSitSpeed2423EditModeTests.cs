using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VContainer;
using VContainer.Unity;

/// <summary>
/// #2423: MOrc hair stays on the animated head while standing and sitting; sit / sit_wait / stand play at the
/// retail wall-clock length ((frames - 1) / 30 from AnimTween) for every race override controller.
/// </summary>
public sealed class MorcHairSitSpeed2423EditModeTests
{
    const string PlayerDir = "Assets/Resources/Data/Animations/Animator/Player/";
    const string Template = "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";

    static readonly string[] Races =
    {
        "FDarkElf", "FDwarf", "FElf", "FFighter", "FMagic", "FOrc", "FShaman",
        "MDarkElf", "MDwarf", "MElf", "MFighter", "MMagic", "MOrc", "MShaman"
    };

    // ---------- item 2: posture speed ----------

    [Test]
    public void Player_Basic_posture_states_carry_the_posture_rate_behaviour()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Template);
        Assert.IsNotNull(controller, Template);
        var seen = new HashSet<string>();
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
        {
            string n = child.state.name;
            if (n != "sit" && n != "sit_wait" && n != "stand")
                continue;
            bool has = false;
            foreach (StateMachineBehaviour b in child.state.behaviours)
                if (b is PlayerStatePostureRate) has = true;
            Assert.IsTrue(has, "Player_Basic state " + n + " must carry PlayerStatePostureRate");
            seen.Add(n);
        }

        CollectionAssert.AreEquivalent(new[] { "sit", "sit_wait", "stand" }, seen);
    }

    [Test]
    public void MOrc_sit_sitwait_stand_match_ukx_wall_clock()
    {
        AssertWallClock("MOrc", "sit", 40f / 12f);
        AssertWallClock("MOrc", "sit_wait", 59f / 30f);
        AssertWallClock("MOrc", "stand", 45f / 15f);
    }

    [Test]
    public void Every_race_posture_state_plays_its_bound_clip_for_the_AnimTween_length()
    {
        foreach (string race in Races)
        {
            foreach (string state in new[] { "sit", "sit_wait", "stand" })
            {
                GameObject go = new GameObject("posture-" + race);
                try
                {
                    Animator animator = go.AddComponent<Animator>();
                    animator.runtimeAnimatorController = LoadOverride(race);
                    Assert.IsTrue(PostureClipTiming.TryFindStateClip(animator, state, out AnimationClip clip),
                        race + " " + state + ": no bound clip");
                    string seq = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clip.name);
                    string prefix = PostureClipTiming.SequencePrefixForState(state);
                    Assert.IsTrue(seq.StartsWith(prefix, StringComparison.OrdinalIgnoreCase),
                        race + " " + state + " bound to " + clip.name);
                    StringAssert.EndsWith("_" + race, seq, race + " " + state + " bound to another race clip " + clip.name);

                    Assert.IsTrue(AnimTweenTable.Instance.TryGetSequenceSeconds(race + "_anim", seq, out float official),
                        race + " " + seq + ": AnimTween frames missing");
                    Assert.IsTrue(PostureClipTiming.TryStateSpeed(animator, state, out float speed, out float seconds));
                    Assert.AreEqual(official, seconds, 0.0005f);
                    Assert.AreEqual(official, clip.length / speed, 0.01f,
                        race + " " + state + ": wall clock clip=" + clip.length + " speed=" + speed);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }

    [Test]
    public void MOrc_sit_then_automatic_sit_wait_each_run_at_their_own_retail_rate()
    {
        GameObject go = new GameObject("morc-sit-playback");
        try
        {
            Animator animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = LoadOverride("MOrc");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play("sit", 0, 0f);
            animator.Update(0f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("sit"));
            animator.Update(0.05f);
            Assert.AreEqual(40f / 12f, SitClipWallClock("MOrc", "sit", animator.speed), 0.05f,
                "sit speed=" + animator.speed);

            int guard = 0;
            while (!animator.GetCurrentAnimatorStateInfo(0).IsName("sit_wait") && guard++ < 2000)
                animator.Update(0.01f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("sit_wait"), "sit must auto-transition to sit_wait");
            for (int i = 0; i < 5; i++) animator.Update(0.01f);
            Assert.IsFalse(animator.IsInTransition(0));
            Assert.AreEqual(59f / 30f, SitClipWallClock("MOrc", "sit_wait", animator.speed), 0.05f,
                "sit_wait speed=" + animator.speed);

            animator.CrossFadeInFixedTime("stand", 0.05f);
            guard = 0;
            while ((!animator.GetCurrentAnimatorStateInfo(0).IsName("stand") || animator.IsInTransition(0)) && guard++ < 2000)
                animator.Update(0.01f);
            animator.Update(0.01f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("stand"));
            Assert.AreEqual(45f / 15f, SitClipWallClock("MOrc", "stand", animator.speed), 0.05f,
                "stand speed=" + animator.speed);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static float SitClipWallClock(string race, string state, float speed)
    {
        GameObject go = new GameObject("len");
        try
        {
            Animator a = go.AddComponent<Animator>();
            a.runtimeAnimatorController = LoadOverride(race);
            Assert.IsTrue(PostureClipTiming.TryFindStateClip(a, state, out AnimationClip clip));
            return clip.length / speed;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static void AssertWallClock(string race, string state, float expectedSeconds)
    {
        GameObject go = new GameObject("posture");
        try
        {
            Animator animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = LoadOverride(race);
            Assert.IsTrue(PostureClipTiming.TryStateSpeed(animator, state, out float speed, out float seconds),
                race + " " + state);
            Assert.AreEqual(expectedSeconds, seconds, 0.002f, race + " " + state + " retail seconds");
            Assert.IsTrue(PostureClipTiming.TryFindStateClip(animator, state, out AnimationClip clip));
            Assert.AreEqual(expectedSeconds, clip.length / speed, 0.01f, race + " " + state + " playback seconds");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static RuntimeAnimatorController LoadOverride(string race)
    {
        string path = PlayerDir + race + ".overrideController";
        var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        Assert.IsNotNull(oc, path);
        return oc;
    }

    // ---------- item 1: hair follows the head ----------

    [Test]
    public void MOrc_and_other_race_hair_stays_on_the_animated_head_standing_and_sitting()
    {
        var saved = TablePacketServices.Models;
        var models = new ModelTable();
        models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: models);
        var host = new GameObject("character-builder");
        var builder = host.AddComponent<CharacterBuilder>();
        var cb = new ContainerBuilder();
        cb.RegisterInstance(models);
        cb.RegisterComponent(builder);
        var resolver = cb.Build();
        resolver.Inject(builder);
        int checkedHair = 0;
        try
        {
            foreach (CharacterRaceAnimation race in Enum.GetValues(typeof(CharacterRaceAnimation)))
            {
                for (byte style = 0; style < 5; style++)
                {
                    GameObject entity = null;
                    try
                    {
                        var app = new PlayerAppearance { HairStyle = style, HairColor = 0, Face = 0 };
                        entity = builder.BuildCharacterBaseInterlude(race, app, EntityType.Player);
                        var gear = entity.GetComponent<UserGear>();
                        gear.Initialize(-1, race);
                        try { builder.AttachFaceAndHair(gear, race, app); }
                        catch (Exception) { continue; }
                        gear.SyncSkinnedMeshes();
                        foreach (Transform t in entity.GetComponentsInChildren<Transform>(true))
                            t.gameObject.SetActive(true);

                        Animator animator = entity.GetComponentInChildren<Animator>(true);
                        animator.Rebind();
                        animator.Update(0f);

                        List<SkinnedMeshRenderer> hairs = HairRenderers(entity);
                        SkinnedMeshRenderer face = FaceRenderer(entity);
                        if (hairs.Count == 0 || face == null)
                            continue;

                        string tag = race + " style " + style;
                        var standOffsets = new Dictionary<SkinnedMeshRenderer, Vector3>();
                        Bounds faceStand = WorldBounds(face);
                        foreach (SkinnedMeshRenderer hair in hairs)
                        {
                            AssertHairOnAnimSkeleton(hair, animator, tag + " standing");
                            standOffsets[hair] = WorldBounds(hair).center - faceStand.center;
                        }

                        AnimationClip sit = null;
                        foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
                            if (c.name.IndexOf(".ao_Sit_" + race, StringComparison.OrdinalIgnoreCase) >= 0) sit = c;
                        if (sit == null)
                            continue;
                        sit.SampleAnimation(animator.gameObject, sit.length);

                        Bounds faceSit = WorldBounds(face);
                        foreach (SkinnedMeshRenderer hair in hairs)
                        {
                            AssertHairOnAnimSkeleton(hair, animator, tag + " sitting");
                            Vector3 sitOffset = WorldBounds(hair).center - faceSit.center;
                            Assert.Less((sitOffset - standOffsets[hair]).magnitude, 0.06f,
                                tag + ": " + hair.name + " moved relative to the face on sit (standing offset "
                                + standOffsets[hair].ToString("F3") + ", sitting " + sitOffset.ToString("F3") + ")");
                            checkedHair++;
                        }
                    }
                    finally
                    {
                        if (entity != null) UnityEngine.Object.DestroyImmediate(entity);
                    }
                }
            }
        }
        finally
        {
            TablePacketServices.RestoreModelsBinding(saved);
            resolver.Dispose();
            UnityEngine.Object.DestroyImmediate(host);
        }

        Assert.Greater(checkedHair, 20, "hair renderers checked");
    }

    static void AssertHairOnAnimSkeleton(SkinnedMeshRenderer hair, Animator animator, string tag)
    {
        Assert.IsNotNull(hair.rootBone, tag + ": " + hair.name + " has no rootBone");
        Assert.IsTrue(hair.rootBone.IsChildOf(animator.transform) || hair.rootBone == animator.transform,
            tag + ": " + hair.name + " rootBone " + hair.rootBone.name + " is not on the animated skeleton");
        foreach (Transform bone in hair.bones)
        {
            Assert.IsNotNull(bone, tag + ": " + hair.name + " has an unbound bone");
            Assert.IsTrue(bone.IsChildOf(animator.transform) || bone == animator.transform,
                tag + ": " + hair.name + " bone " + bone.name + " is not on the animated skeleton");
        }
    }

    static List<SkinnedMeshRenderer> HairRenderers(GameObject entity)
    {
        var list = new List<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer smr in entity.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.enabled && smr.sharedMesh != null && CharacterHairMeshQuery.IsHairSkinnedMeshName(smr.name))
                list.Add(smr);
        return list;
    }

    static SkinnedMeshRenderer FaceRenderer(GameObject entity)
    {
        foreach (SkinnedMeshRenderer smr in entity.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.enabled && smr.sharedMesh != null && smr.name.IndexOf("_f.", StringComparison.OrdinalIgnoreCase) >= 0)
                return smr;
        return null;
    }

    static Bounds WorldBounds(SkinnedMeshRenderer smr)
    {
        var baked = new Mesh();
        smr.BakeMesh(baked, true);
        Vector3[] v = baked.vertices;
        var b = new Bounds(smr.transform.TransformPoint(v[0]), Vector3.zero);
        for (int i = 1; i < v.Length; i++)
            b.Encapsulate(smr.transform.TransformPoint(v[i]));
        UnityEngine.Object.DestroyImmediate(baked);
        return b;
    }
}
