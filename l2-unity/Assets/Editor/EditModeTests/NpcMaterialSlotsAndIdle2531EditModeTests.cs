using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2531: Systemic guards for NPC multi-slot material assignments (e.g. Trader Kunai / Adventure Guildsman
/// e_trader_FOrc_m00 and the broader LineageNPCs family) and peaceful looping idle clip bindings.
/// </summary>
public sealed class NpcMaterialSlotsAndIdle2531EditModeTests
{
    const string NpcOverrideFolder = "Assets/Resources/Data/Animations/Animator/Npc";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [TestCase("LineageNPCs", "e_trader_FOrc_m00")]
    [TestCase("LineageNPCs", "e_mageguild_teacher_FOrc_m00")]
    [TestCase("LineageNPCs", "e_teleporter_FOrc_m00")]
    [TestCase("LineageNPCs", "e_clergyman_FOrc_m00")]
    public void FemaleOrcNpcPrefabs_HaveDistinctBodyDressFaceHairMaterialSlots(string pkg, string stem)
    {
        string prefabPath = $"Assets/Resources/Data/Animations/{pkg}/{stem}/{stem}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "Missing prefab: " + prefabPath);

        var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Assert.IsNotNull(smr, "Missing SkinnedMeshRenderer on " + prefabPath);
        Assert.AreEqual(4, smr.sharedMaterials.Length, stem + " must expose 4 submesh material slots (b00, b01, f, h)");

        string[] names = smr.sharedMaterials.Select(m => m != null ? m.name.ToLowerInvariant() : "null").ToArray();
        Assert.AreEqual(4, names.Distinct().Count(),
            $"{stem} collapsed material slots: [{string.Join(", ", names)}]");
        StringAssert.EndsWith("_t00_b00", names[0], stem + " slot 0 must be body (_t00_b00)");
        StringAssert.EndsWith("_t00_b01", names[1], stem + " slot 1 must be legs/dress (_t00_b01)");
        StringAssert.EndsWith("_t00_f", names[2], stem + " slot 2 must be face (_t00_f)");
        StringAssert.EndsWith("_t00_h", names[3], stem + " slot 3 must be hair (_t00_h)");
    }

    [Test]
    public void AllShippedMultiSlotNpcPrefabs_DoNotCollapseAllSlotsToOneMaterial()
    {
        string[] roots =
        {
            "Assets/Resources/Data/Animations/LineageNPCs",
            "Assets/Resources/Data/Animations/LineageNPCs4",
            "Assets/Resources/Data/Animations/LineageNPCsEV"
        };

        var collapsed = new List<string>();
        foreach (string root in roots)
        {
            if (!AssetDatabase.IsValidFolder(root))
                continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                    continue;
                foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = smr.sharedMaterials;
                    if (mats == null || mats.Length < 2)
                        continue;
                    var nonNull = mats.Where(m => m != null && m.name != "Lit").ToArray();
                    if (nonNull.Length == 0)
                        continue;
                    int distinct = nonNull.Distinct().Count();
                    if (distinct <= 1)
                        collapsed.Add($"{path} ({smr.name}: {mats.Length}x {nonNull[0].name})");
                }
            }
        }

        Assert.IsEmpty(collapsed,
            "Multi-slot NPC prefabs must not collapse all submesh material slots onto a single material:\n"
            + string.Join("\n", collapsed));
    }

    [Test]
    public void TraderFOrc_WaitSlot_IsLoopingWaitHand_BakedAndRuntimeBound()
    {
        string ocPath = NpcOverrideFolder + "/e_trader_FOrc_m00.overrideController";
        var asset = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ocPath);
        Assert.IsNotNull(asset, "Missing " + ocPath);

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(asset.overridesCount);
        asset.GetOverrides(pairs);
        AnimationClip waitKey = pairs.FirstOrDefault(p => p.Key != null && NpcWaitClipResolver.IsBaseWaitSlot(p.Key.name)).Key;
        Assert.IsNotNull(waitKey, "Base wait slot missing on " + ocPath);

        AnimationClip bakedWait = asset[waitKey];
        Assert.IsNotNull(bakedWait, "Baked wait clip is null on " + ocPath);
        StringAssert.Contains("wait_hand", bakedWait.name.ToLowerInvariant());
        StringAssert.DoesNotContain("spwait", bakedWait.name.ToLowerInvariant());
        Assert.IsTrue(bakedWait.isLooping, "Baked e_trader_FOrc_m00 wait clip must loop (m_LoopTime=1)");

        AnimatorOverrideController runtimeOc = UnityEngine.Object.Instantiate(asset);
        try
        {
            runtimeOc[waitKey] = null;
            NpcAnimationClipBinder.Bind(runtimeOc, "e_trader_forc_m00", null);
            AnimationClip boundWait = runtimeOc[waitKey];
            Assert.IsNotNull(boundWait, "Runtime NpcAnimationClipBinder failed to resolve e_trader_FOrc_m00 wait_Hand");
            StringAssert.Contains("wait_hand", boundWait.name.ToLowerInvariant());
            Assert.IsTrue(boundWait.isLooping, "Runtime-bound e_trader_FOrc_m00 wait clip must loop");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(runtimeOc);
        }
    }

    [Test]
    public void AllShippedNpcOverrideControllers_BaseWaitSlot_IsNotSpWaitOrDeathWait_AndLoops()
    {
        var failures = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:AnimatorOverrideController", new[] { NpcOverrideFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith("castle_kent_statue_jewel_m00.overrideController", StringComparison.OrdinalIgnoreCase))
                continue;

            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (oc == null)
                continue;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
            oc.GetOverrides(pairs);
            foreach (var kv in pairs)
            {
                if (kv.Key == null || !NpcWaitClipResolver.IsBaseWaitSlot(kv.Key.name))
                    continue;
                if (kv.Value == null)
                    continue;
                string v = kv.Value.name.ToLowerInvariant();
                if (v.Contains("spwait") || v.Contains("deathwait") || v.Contains("death_wait") || v.Contains("atkwait"))
                    failures.Add($"{path}: wait slot bound to non-peaceful clip '{kv.Value.name}'");
                else if (!kv.Value.isLooping)
                    failures.Add($"{path}: wait clip '{kv.Value.name}' has isLooping=false");
            }
        }

        Assert.IsEmpty(failures, "Invalid NPC wait slot bindings:\n" + string.Join("\n", failures));
    }

    [Test]
    public void L2NpcImportBatch_PickSingleSlotMaterial_DoesNotFalseMatchFemaleRaceCode()
    {
        var body = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "b00" };
        var face = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "f" };
        var hair = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "h" };
        try
        {
            var mats = new Dictionary<string, Material>
            {
                ["_t00_b00"] = body,
                ["_t00_f"] = face,
                ["_t00_h"] = hair,
            };

            Assert.AreSame(body, L2NpcImportBatch.PickSingleSlotMaterial("e_trader_FOrc_m00", mats),
                "_FOrc must not false-match _f (face)");
            Assert.AreSame(body, L2NpcImportBatch.PickSingleSlotMaterial("a_hardins_pupil_MHuman_m00", mats),
                "_hardins must not false-match _h (hair)");
            Assert.AreSame(face, L2NpcImportBatch.PickSingleSlotMaterial("e_trader_FOrc_m00_t00_f", mats));
            Assert.AreSame(hair, L2NpcImportBatch.PickSingleSlotMaterial("e_trader_FOrc_m00_t00_h", mats));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(body);
            UnityEngine.Object.DestroyImmediate(face);
            UnityEngine.Object.DestroyImmediate(hair);
        }
    }

    [Test]
    public void L2NpcImportBatch_SelectClipForSlot_NeverPicksSpWaitOrDeathWaitForWaitSlot()
    {
        var spWait = new AnimationClip { name = "e_trader_FOrc_m00.ao_SpWait01" };
        var deathWait = new AnimationClip { name = "e_trader_MOrc_m00.ao_deathwait_Hand" };
        var waitHand = new AnimationClip { name = "e_trader_FOrc_m00.ao_Wait_Hand" };
        var social = new AnimationClip { name = "e_trader_FOrc_m00.ao_Social01" };
        try
        {
            var clips = new Dictionary<string, AnimationClip>
            {
                ["spwait01"] = spWait,
                ["deathwait_hand"] = deathWait,
                ["social01"] = social,
                ["wait_hand"] = waitHand,
            };

            Assert.AreSame(waitHand, L2NpcImportBatch.SelectClipForSlot("a_traderA_FHuman_m00.ao_wait_Hand.004", clips));
            Assert.AreSame(spWait, L2NpcImportBatch.SelectClipForSlot("a_traderA_FHuman_m00.ao_spwait01.010", clips));
            Assert.AreSame(deathWait, L2NpcImportBatch.SelectClipForSlot("a_traderA_FHuman_m00.ao_DeathWait_Hand.008", clips));
            Assert.AreSame(social, L2NpcImportBatch.SelectClipForSlot("a_traderA_FHuman_m00.ao_social01.010", clips));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(spWait);
            UnityEngine.Object.DestroyImmediate(deathWait);
            UnityEngine.Object.DestroyImmediate(waitHand);
            UnityEngine.Object.DestroyImmediate(social);
        }
    }
}
