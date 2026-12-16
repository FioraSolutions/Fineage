using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2351 — every player armor/face/hair SMR bone must remap onto the animated body skeleton.
/// MOrc helmet meshes use <c>Sword Bone</c> / <c>Dummy*</c> chains that retail keeps on the actor rig
/// but the anim FBX names differently; <see cref="SkinnedMeshSync"/> installs those joints under mapped parents.
/// </summary>
public sealed class SkinnedMeshSyncPartBoneEditModeTests
{
    static string AnimRootDisk => Path.Combine(Application.dataPath, "Resources/Data/Animations");
    const string AnimRootAssets = "Assets/Resources/Data/Animations";

    [Test]
    public void Player_part_mesh_bones_bind_to_anim_skeleton()
    {
        var failures = new List<string>();
        foreach (var layout in InterludeSocialAnimationCatalog.AllRaces())
        {
            string actor = layout.ClipRaceSuffix;
            if (!TryResolveModelsDirectory(layout.FamilyFolder, actor, out string modelsDir, out string modelsFailure))
            {
                failures.Add(modelsFailure);
                continue;
            }

            if (!TryLoadAnimSkeletonPrefab(layout.FamilyFolder, actor, out GameObject animPrefab, out string expectedPrefabPath))
            {
                failures.Add(actor + ": missing anim skeleton prefab at MeterRig path " + expectedPrefabPath);
                continue;
            }

            foreach (string fbxPath in PartMeshFbxPaths(modelsDir))
            {
                if (!IsPlayerPartMesh(Path.GetFileNameWithoutExtension(fbxPath), actor))
                    continue;
                try
                {
                    AssertPartFbxBindsToAnimSkeleton(actor, animPrefab, fbxPath, failures);
                }
                catch (System.Exception ex)
                {
                    failures.Add(ex.Message);
                }
            }
        }

        CollectionAssert.IsEmpty(
            failures,
            "part mesh bones must resolve on the anim skeleton (#2351): "
            + string.Join(" || ", failures.Take(12)));
    }

    /// <summary>
    /// Back-hair part bones must be placed from anim rest + part bindposes, not live head pose mid-clip.
    /// </summary>
    [Test]
    public void Part_hair_joint_local_unchanged_when_animator_not_at_rest()
    {
        const string actor = "FDarkElf";
        const string familyFolder = "DarkElf";
        const string bhFbx = AnimRootAssets + "/DarkElf/FDarkElf/Models/FDarkElf_m000_m00_bh.fbx";
        const string walkClipPath =
            AnimRootAssets + "/DarkElf/FDarkElf/Clips/FDarkElf_m000_b.ao_walk_1HS_FDarkElf.anim";

        Assert.IsTrue(
            TryLoadAnimSkeletonPrefab(familyFolder, actor, out GameObject animPrefab, out _),
            "FDarkElf anim prefab missing");
        AnimationClip walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(walkClipPath);
        Assert.IsNotNull(walkClip, "walk clip missing: " + walkClipPath);
        GameObject partPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bhFbx);
        Assert.IsNotNull(partPrefab, "bh fbx missing: " + bhFbx);

        GameObject rigRoot = new GameObject("rig_hair_rest");
        try
        {
            var model = new GameObject("model");
            model.transform.SetParent(rigRoot.transform, false);

            GameObject anim = Object.Instantiate(animPrefab);
            anim.name = actor + "_anim";
            anim.transform.SetParent(model.transform, false);
            var sync = anim.GetComponent<SkinnedMeshSync>();
            Assert.IsNotNull(sync);
            BootstrapAnimRestCache(sync);

            const string partName = "FDarkElf_m000_m00_bh";
            InstantiatePartAndSync(model, partPrefab, partName, sync);

            Transform head = FindDeepChild(anim.transform, "Bip01_head");
            Assert.IsNotNull(head, "Bip01_head missing on FDarkElf anim");
            Transform hairRest = FindMappedBoneOnBh(model, partName, "hair01");
            Assert.IsNotNull(hairRest, "hair01 missing after rest sync");
            Assert.AreEqual(head, hairRest.parent, "hair01 should parent to head after sync");
            Transform hairChildRest = FindMappedBoneOnBh(model, partName, "Hair02");
            Assert.IsNotNull(hairChildRest, "Hair02 missing after rest sync");
            Assert.AreEqual(hairRest, hairChildRest.parent, "Hair02 should parent to hair01");

            HairJointLocals restHair01 = HairJointLocals.Capture(hairRest);
            HairJointLocals restHair02 = HairJointLocals.Capture(hairChildRest);
            Quaternion headRotAtRest = head.rotation;

            float sampleTime = walkClip.length * 0.5f;
            walkClip.SampleAnimation(anim, sampleTime);
            Assert.Greater(
                Quaternion.Angle(headRotAtRest, head.rotation),
                0.5f,
                "walk clip should move Bip01_head away from rest");

            DestroyChildNamed(model.transform, partName);
            InstantiatePartAndSync(model, partPrefab, partName, sync);

            Transform hairAnimated = FindMappedBoneOnBh(model, partName, "hair01");
            Assert.IsNotNull(hairAnimated, "hair01 missing after mid-clip sync");
            Transform hairChildAnimated = FindMappedBoneOnBh(model, partName, "Hair02");
            Assert.IsNotNull(hairChildAnimated, "Hair02 missing after mid-clip sync");

            restHair01.AssertMatches(hairAnimated, "hair01");
            restHair02.AssertMatches(hairChildAnimated, "Hair02");
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
    }

    readonly struct HairJointLocals
    {
        public readonly Vector3 LocalPosition;
        public readonly Quaternion LocalRotation;
        public readonly Vector3 LocalScale;

        HairJointLocals(Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            LocalPosition = localPosition;
            LocalRotation = localRotation;
            LocalScale = localScale;
        }

        public static HairJointLocals Capture(Transform bone)
        {
            return new HairJointLocals(bone.localPosition, bone.localRotation, bone.localScale);
        }

        public void AssertMatches(Transform bone, string label)
        {
            Assert.Less(Vector3.Distance(LocalPosition, bone.localPosition), 1e-4f, label + " localPosition");
            Assert.Less(Quaternion.Angle(LocalRotation, bone.localRotation), 0.1f, label + " localRotation");
            Assert.Less(Vector3.Distance(LocalScale, bone.localScale), 1e-4f, label + " localScale");
        }
    }

    static void InstantiatePartAndSync(GameObject model, GameObject partPrefab, string partName, SkinnedMeshSync sync)
    {
        GameObject partInst = Object.Instantiate(partPrefab);
        partInst.name = partName;
        partInst.transform.SetParent(model.transform, false);
        sync.SyncMesh();
    }

    /// <summary>Edit Mode does not run <see cref="MonoBehaviour"/> Awake on Instantiate; runtime captures rest there once.</summary>
    static void BootstrapAnimRestCache(SkinnedMeshSync sync)
    {
        Assert.IsNotNull(sync);
        MethodInfo awake = typeof(SkinnedMeshSync).GetMethod(
            "Awake",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(awake, "SkinnedMeshSync.Awake");
        awake.Invoke(sync, null);
    }

    static void DestroyChildNamed(Transform parent, string childName)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child != null && child.name == childName)
                Object.DestroyImmediate(child.gameObject);
        }
    }

    static Transform FindDeepChild(Transform root, string boneName)
    {
        if (root == null || string.IsNullOrEmpty(boneName))
            return null;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && t.name == boneName)
                return t;
        }

        return null;
    }

    static Transform FindMappedBoneOnBh(GameObject model, string partName, string boneName)
    {
        foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr == null || L2ActorMeshPolicy.IsSkeletonPlaceholder(smr.name))
                continue;
            if (smr.name.IndexOf(partName, System.StringComparison.OrdinalIgnoreCase) < 0
                && smr.name.IndexOf("_bh", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            Transform[] bones = smr.bones;
            if (bones == null)
                continue;
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                if (bone != null && bone.name == boneName)
                    return bone;
            }
        }

        return null;
    }

    static void AssertPartFbxBindsToAnimSkeleton(
        string actor,
        GameObject animPrefab,
        string fbxAssetPath,
        List<string> failures)
    {
        GameObject rigRoot = new GameObject("rig_" + actor);
        try
        {
            var model = new GameObject("model");
            model.transform.SetParent(rigRoot.transform, false);

            GameObject anim = Object.Instantiate(animPrefab);
            anim.name = actor + "_anim";
            anim.transform.SetParent(model.transform, false);
            var sync = anim.GetComponent<SkinnedMeshSync>();
            if (sync == null)
            {
                failures.Add(actor + " anim prefab missing SkinnedMeshSync");
                return;
            }

            try
            {
                BootstrapAnimRestCache(sync);
            }
            catch (System.Exception ex)
            {
                failures.Add(actor + " anim rest bootstrap failed: " + ex.Message);
                return;
            }

            GameObject part = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            if (part == null)
            {
                failures.Add("missing part FBX " + fbxAssetPath);
                return;
            }
            GameObject partInst = Object.Instantiate(part);
            partInst.name = Path.GetFileNameWithoutExtension(fbxAssetPath);
            partInst.transform.SetParent(model.transform, false);

            sync.SyncMesh();

            Transform animRoot = sync.transform;
            bool partSmr = false;
            foreach (SkinnedMeshRenderer smr in partInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (L2ActorMeshPolicy.IsSkeletonPlaceholder(smr.name))
                    continue;
                partSmr = true;
                if (smr == null)
                {
                    failures.Add(actor + " " + fbxAssetPath + ": null SkinnedMeshRenderer on part");
                    continue;
                }

                Transform[] bones = smr.bones;
                if (bones == null || bones.Length == 0)
                {
                    failures.Add(actor + " " + fbxAssetPath + " smr=" + smr.name + ": skinned mesh has no bones");
                    continue;
                }

                for (int i = 0; i < bones.Length; i++)
                {
                    Transform bone = bones[i];
                    if (bone == null)
                    {
                        failures.Add(actor + " " + fbxAssetPath + " smr=" + smr.name + " bone index " + i + " is null after sync");
                        continue;
                    }
                    if (!bone.IsChildOf(animRoot))
                    {
                        failures.Add(
                            actor + " " + fbxAssetPath + " smr=" + smr.name + " bone=" + bone.name
                            + " is not under anim root " + animRoot.name);
                    }
                }
            }

            if (!partSmr)
                failures.Add(actor + " " + fbxAssetPath + ": no SkinnedMeshRenderer on part mesh");
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
    }

    /// <summary>
    /// Flattened anim skeleton prefab path — same order as <c>L2MeterRigs.FromActorDirectory</c> AnimPrefab.
    /// </summary>
    static bool TryLoadAnimSkeletonPrefab(
        string familyFolder,
        string actor,
        out GameObject prefab,
        out string resolvedAssetPath)
    {
        string actorAssets = AnimRootAssets + "/" + familyFolder + "/" + actor;
        string animPrefab = actorAssets + "/Models/anim/" + actor + "_anim.prefab";
        string animUserInAnimDir = actorAssets + "/Models/anim/" + actor + "_anim_user.prefab";
        string actorUser = actorAssets + "/" + actor + "_anim_user.prefab";

        if (AssetExists(animPrefab))
        {
            resolvedAssetPath = animPrefab;
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(animPrefab);
            return prefab != null;
        }

        if (AssetExists(animUserInAnimDir))
        {
            resolvedAssetPath = animUserInAnimDir;
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(animUserInAnimDir);
            return prefab != null;
        }

        resolvedAssetPath = actorUser;
        if (!AssetExists(actorUser))
        {
            prefab = null;
            return false;
        }

        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(actorUser);
        return prefab != null;
    }

    static bool AssetExists(string assetsPath)
    {
        string disk = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, assetsPath);
        return File.Exists(disk);
    }

    /// <summary>
    /// Clip/orc prefabs can live under <c>FamilyFolder</c> while Models sit under another pack folder
    /// (MeterRig: Shaman/MShaman Models, Orc/MShaman clips). Locate Models by actor id under Animations/*.
    /// </summary>
    static bool TryResolveModelsDirectory(
        string clipFamilyFolder,
        string actor,
        out string modelsDir,
        out string failure)
    {
        string clipActorDir = Path.Combine(AnimRootDisk, clipFamilyFolder, actor);
        string underClip = Path.Combine(clipActorDir, "Models");
        if (Directory.Exists(underClip))
        {
            modelsDir = underClip;
            failure = null;
            return true;
        }

        foreach (string packDir in Directory.GetDirectories(AnimRootDisk))
        {
            string candidate = Path.Combine(packDir, actor, "Models");
            if (Directory.Exists(candidate))
            {
                modelsDir = candidate;
                failure = null;
                return true;
            }
        }

        modelsDir = null;
        failure = actor + ": missing Models under " + underClip
            + " or Animations/*/" + actor + "/Models (MeterRig split pack)";
        return false;
    }

    static IEnumerable<string> PartMeshFbxPaths(string modelsDir)
    {
        foreach (string file in Directory.GetFiles(modelsDir, "*.fbx", SearchOption.AllDirectories))
        {
            string normalised = file.Replace('\\', '/');
            if (normalised.Contains("/anim/", System.StringComparison.OrdinalIgnoreCase))
                continue;
            string assetPath = "Assets" + normalised.Substring(Application.dataPath.Length);
            yield return assetPath.Replace('\\', '/');
        }
    }

    /// <summary>Default paperdoll slots (u/l/g/b/face/hair), not the naked body mesh or placeholder .mo.</summary>
    static bool IsPlayerPartMesh(string meshName, string actor)
    {
        if (string.IsNullOrEmpty(meshName) || string.IsNullOrEmpty(actor))
            return false;
        if (!meshName.StartsWith(actor + "_m", System.StringComparison.OrdinalIgnoreCase))
            return false;
        if (meshName.EndsWith("_b", System.StringComparison.OrdinalIgnoreCase))
            return false;
        if (meshName.EndsWith(".mo", System.StringComparison.OrdinalIgnoreCase))
            return false;
        return meshName.Contains("_m000_", System.StringComparison.OrdinalIgnoreCase)
            || meshName.Contains("_m001_", System.StringComparison.OrdinalIgnoreCase);
    }
}