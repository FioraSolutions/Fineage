using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
            AnimatorOverrideController built =
                NpcAnimationClipBinder.BuildLocomotionOverride(runtimeOc, "e_trader_forc_m00", null);
            Assert.IsNotNull(built);
            AnimationClip boundWait = built[waitKey];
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

    [TestCase("LineageNPCs", "e_patriarch_MOrc_m00", 4)]
    [TestCase("LineageNPCs", "a_fighterguild_master_FHuman_m00", 4)]
    [TestCase("LineageNPCs", "e_teleporter_FDwarf_m00", 2)]
    public void RepairedShaderNpcPrefabs_2546_HaveDistinctNonDuplicateSlotTextures(string pkg, string stem, int expectedSlots)
    {
        string prefabPath = $"Assets/Resources/Data/Animations/{pkg}/{stem}/{stem}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "Missing prefab: " + prefabPath);

        var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Assert.IsNotNull(smr, "Missing SkinnedMeshRenderer on " + prefabPath);
        Assert.AreEqual(expectedSlots, smr.sharedMaterials.Length, $"{stem} must expose {expectedSlots} material slots");

        var seenHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < smr.sharedMaterials.Length; i++)
        {
            Material mat = smr.sharedMaterials[i];
            Assert.IsNotNull(mat, $"{stem} slot {i} material is null");
            Texture tex = GetPrimaryTexture(mat);
            Assert.IsNotNull(tex, $"{stem} slot {i} ({mat.name}) has no primary texture");

            string texAssetPath = AssetDatabase.GetAssetPath(tex);
            Assert.IsFalse(string.IsNullOrEmpty(texAssetPath), $"{stem} slot {i} texture has no asset path");
            string fullPath = Path.GetFullPath(texAssetPath);
            Assert.IsTrue(File.Exists(fullPath), "Missing texture file: " + fullPath);

            string sha = ComputeFileSha256(fullPath);
            if (seenHashes.TryGetValue(sha, out string prevSlot))
            {
                Assert.Fail(
                    $"{stem} slot {i} ({mat.name} -> {texAssetPath}) has byte-identical texture file to {prevSlot} (sha256={sha})");
            }
            seenHashes[sha] = $"slot {i} ({mat.name} -> {texAssetPath})";
        }
    }

    [Test]
    public void PatriarchMOrc_BodyTextures_Are512x512_AndB01UsesAlphaClipCutout()
    {
        const string prefabPath = "Assets/Resources/Data/Animations/LineageNPCs/e_patriarch_MOrc_m00/e_patriarch_MOrc_m00.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, "Missing prefab: " + prefabPath);

        var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Assert.IsNotNull(smr);
        Assert.AreEqual(4, smr.sharedMaterials.Length);

        Material b00 = smr.sharedMaterials[0];
        Material b01 = smr.sharedMaterials[1];
        Texture b00Tex = GetPrimaryTexture(b00);
        Texture b01Tex = GetPrimaryTexture(b01);
        Assert.IsNotNull(b00Tex);
        Assert.IsNotNull(b01Tex);
        Assert.AreEqual(512, b00Tex.width, "e_patriarch_MOrc_m00_t00_b00 must be 512px wide (Interlude e_patriarch_MOrc_t00_b00_sp)");
        Assert.AreEqual(512, b00Tex.height, "e_patriarch_MOrc_m00_t00_b00 must be 512px tall");
        Assert.AreEqual(512, b01Tex.width, "e_patriarch_MOrc_m00_t00_b01 must be 512px wide (Interlude e_patriarch_MOrcc_t00_b01_sp + b01_or)");
        Assert.AreEqual(512, b01Tex.height, "e_patriarch_MOrc_m00_t00_b01 must be 512px tall");
        Assert.GreaterOrEqual(b01.GetFloat("_AlphaClip"), 0.5f,
            "e_patriarch_MOrc_m00_t00_b01 is an Interlude FinalBlend(AlphaTest=true) and must enable _AlphaClip");
        Assert.IsTrue(b01.IsKeywordEnabled("_ALPHATEST_ON"),
            "e_patriarch_MOrc_m00_t00_b01 must enable _ALPHATEST_ON");
    }

    [Test]
    public void AllShippedMultiSlotNpcPrefabs_DoNotShareByteIdenticalSlotTextureFiles()
    {
        string[] roots =
        {
            "Assets/Resources/Data/Animations/LineageNPCs",
            "Assets/Resources/Data/Animations/LineageNPCs4",
            "Assets/Resources/Data/Animations/LineageNPCsEV"
        };

        var hashCache = new Dictionary<string, string>(StringComparer.Ordinal);
        var duplicates = new List<string>();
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

                    var seen = new Dictionary<string, string>(StringComparer.Ordinal);
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material mat = mats[i];
                        if (mat == null || !HasDistinctNpcSlotSuffix(mat.name))
                            continue;
                        Texture tex = GetPrimaryTexture(mat);
                        if (tex == null)
                            continue;
                        string texPath = AssetDatabase.GetAssetPath(tex);
                        if (string.IsNullOrEmpty(texPath))
                            continue;
                        string fullPath = Path.GetFullPath(texPath);
                        if (!File.Exists(fullPath))
                            continue;

                        if (!hashCache.TryGetValue(fullPath, out string sha))
                        {
                            sha = ComputeFileSha256(fullPath);
                            hashCache[fullPath] = sha;
                        }

                        if (seen.TryGetValue(sha, out string prevMat) &&
                            !string.Equals(prevMat, mat.name, StringComparison.OrdinalIgnoreCase))
                        {
                            duplicates.Add($"{path} ({smr.name}): '{prevMat}' and '{mat.name}' share byte-identical texture '{texPath}'");
                        }
                        else
                        {
                            seen[sha] = mat.name;
                        }
                    }
                }
            }
        }

        Assert.IsEmpty(duplicates,
            "Multi-slot NPC prefabs must not bind distinct _b/_f/_h slots to byte-identical texture files:\n"
            + string.Join("\n", duplicates));
    }

    static Texture GetPrimaryTexture(Material mat)
    {
        if (mat == null)
            return null;
        if (mat.HasProperty("_BaseMap"))
        {
            Texture t = mat.GetTexture("_BaseMap");
            if (t != null)
                return t;
        }
        if (mat.HasProperty("_MainTex"))
            return mat.GetTexture("_MainTex");
        return null;
    }

    static bool HasDistinctNpcSlotSuffix(string matName)
    {
        if (string.IsNullOrEmpty(matName))
            return false;
        string lower = matName.ToLowerInvariant();
        if (lower.EndsWith("_f") || lower.EndsWith("_h"))
            return true;
        int idx = lower.LastIndexOf("_b", StringComparison.Ordinal);
        if (idx >= 0 && idx + 2 < lower.Length)
        {
            for (int i = idx + 2; i < lower.Length; i++)
            {
                if (!char.IsDigit(lower[i]))
                    return false;
            }
            return true;
        }
        return false;
    }

    static string ComputeFileSha256(string fullPath)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(fullPath))
        {
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
