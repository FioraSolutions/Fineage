using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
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
    public void Attached_paperdoll_m010_upper_binds_to_anim_skeleton()
    {
        const string actor = "MFighter";
        const string familyFolder = "Fighter";
        const string fbx = AnimRootAssets + "/Fighter/MFighter/Models/MFighter_m010_u.fbx";
        Assert.IsTrue(AssetExists(fbx), "MFighter_m010_u.fbx missing: " + fbx);

        Assert.IsTrue(
            TryLoadAnimSkeletonPrefab(familyFolder, actor, out GameObject animPrefab, out _),
            "MFighter anim prefab missing");

        var failures = new List<string>();
        AssertPartFbxBindsToAnimSkeleton(actor, animPrefab, fbx, failures);
        CollectionAssert.IsEmpty(failures, string.Join(" || ", failures));
    }

    [Test]
    public void SyncMesh_skips_smr_parented_under_anim_root()
    {
        const string actor = "MFighter";
        const string fbx = AnimRootAssets + "/Fighter/MFighter/Models/MFighter_m010_u.fbx";
        Assert.IsTrue(
            TryLoadAnimSkeletonPrefab("Fighter", actor, out GameObject animPrefab, out _),
            "MFighter anim prefab missing");

        GameObject rigRoot = new GameObject("rig_anim_skip");
        try
        {
            var model = new GameObject("model");
            model.transform.SetParent(rigRoot.transform, false);

            GameObject anim = Object.Instantiate(animPrefab);
            anim.name = actor + "_anim";
            anim.transform.SetParent(model.transform, false);
            var sync = anim.GetComponent<SkinnedMeshSync>();
            Assert.IsNotNull(sync);
            sync.CaptureAnimRestPose();

            GameObject partPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            Assert.IsNotNull(partPrefab, fbx);
            GameObject onAnim = Object.Instantiate(partPrefab);
            onAnim.name = "MFighter_m010_u_on_anim";
            onAnim.transform.SetParent(anim.transform, false);
            GameObject onGear = Object.Instantiate(partPrefab);
            onGear.name = "MFighter_m010_u_on_gear";
            onGear.transform.SetParent(model.transform, false);

            SkinnedMeshRenderer onAnimSmr = onAnim.GetComponentInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer onGearSmr = onGear.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(onAnimSmr);
            Assert.IsNotNull(onGearSmr);
            Assert.IsNotEmpty(onAnimSmr.bones);
            Assert.IsNotEmpty(onGearSmr.bones);

            Transform onAnimBoneBefore = onAnimSmr.bones[0];
            Transform onGearBoneBefore = onGearSmr.bones[0];

            sync.SyncMesh();

            Assert.AreSame(
                onAnimBoneBefore,
                onAnimSmr.bones[0],
                "SMR under anim root must not be remapped by SyncMesh");
            Assert.AreNotSame(
                onGearBoneBefore,
                onGearSmr.bones[0],
                "gear sibling SMR must remap onto anim skeleton");
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
    }

    [Test]
    public void Skeleton_placeholder_gear_smr_unmapped_bone_throws_binding_exception()
    {
        const string actor = "MOrc";
        Assert.IsTrue(
            TryLoadAnimSkeletonPrefab("Orc", actor, out GameObject animPrefab, out _),
            "MOrc anim prefab missing");

        GameObject rigRoot = new GameObject("rig_placeholder_throw");
        try
        {
            var model = new GameObject("model");
            model.transform.SetParent(rigRoot.transform, false);

            GameObject anim = Object.Instantiate(animPrefab);
            anim.name = actor + "_anim";
            anim.transform.SetParent(model.transform, false);
            var sync = anim.GetComponent<SkinnedMeshSync>();
            Assert.IsNotNull(sync);
            sync.CaptureAnimRestPose();

            SkinnedMeshRenderer placeholder = null;
            foreach (SkinnedMeshRenderer smr in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr != null && L2ActorMeshPolicy.IsSkeletonPlaceholder(smr.name))
                {
                    placeholder = smr;
                    break;
                }
            }

            Assert.IsNotNull(placeholder, "MOrc anim missing skeleton placeholder SMR");

            var slot = new GameObject("gear_placeholder_slot");
            slot.transform.SetParent(model.transform, false);
            GameObject placeholderGear = Object.Instantiate(placeholder.gameObject);
            placeholderGear.transform.SetParent(slot.transform, false);
            SkinnedMeshRenderer gearSmr = placeholderGear.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(gearSmr);

            Transform orphan = new GameObject("OrphanPlaceholderBone").transform;
            orphan.SetParent(gearSmr.transform, false);
            Transform[] bones = gearSmr.bones;
            Assert.IsNotEmpty(bones);
            bones[0] = orphan;
            gearSmr.bones = bones;

            Assert.That(
                () => sync.SyncMesh(),
                Throws.InstanceOf<SkinnedMeshBoneBindingException>());
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
    }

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

    [Test]
    public void MOrc_back_hair_bones_stay_on_anim_skeleton_after_ChairSit_sample()
    {
        const string actor = "MOrc";
        const string familyFolder = "Orc";
        const string bhFbx = AnimRootAssets + "/Orc/MOrc/Models/MOrc_m000_m00_bh.fbx";
        const string sitClipPath =
            AnimRootAssets + "/Orc/MOrc/Clips/MOrc_m000_b.ao_ChairSit_MOrc.anim";

        Assert.IsTrue(AssetExists(bhFbx), "MOrc back-hair fbx missing: " + bhFbx);
        Assert.IsTrue(
            TryLoadAnimSkeletonPrefab(familyFolder, actor, out GameObject animPrefab, out _),
            "MOrc anim prefab missing");
        AnimationClip sitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(sitClipPath);
        Assert.IsNotNull(sitClip, "ChairSit clip missing: " + sitClipPath);
        GameObject partPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bhFbx);
        Assert.IsNotNull(partPrefab, bhFbx);

        GameObject rigRoot = new GameObject("rig_morc_bh_sit");
        try
        {
            var model = new GameObject("model");
            model.transform.SetParent(rigRoot.transform, false);

            GameObject anim = Object.Instantiate(animPrefab);
            anim.name = actor + "_anim";
            anim.transform.SetParent(model.transform, false);
            var sync = anim.GetComponent<SkinnedMeshSync>();
            Assert.IsNotNull(sync);
            sync.CaptureAnimRestPose();

            const string partName = "MOrc_m000_m00_bh";
            sitClip.SampleAnimation(anim, sitClip.length * 0.65f);
            InstantiatePartAndSync(model, partPrefab, partName, sync);

            Transform animRoot = sync.transform;
            Transform head = FindDeepChild(anim.transform, "Bip01_head");
            Assert.IsNotNull(head, "Bip01_head missing on MOrc anim");

            SkinnedMeshRenderer bhSmr = null;
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr != null && smr.name.IndexOf("_bh", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bhSmr = smr;
                    break;
                }
            }

            Assert.IsNotNull(bhSmr, "MOrc _bh SMR missing after sync");
            Assert.IsNotEmpty(bhSmr.bones);
            foreach (Transform bone in bhSmr.bones)
            {
                if (bone == null)
                    continue;
                Assert.IsTrue(
                    bone.IsChildOf(animRoot),
                    "bone " + bone.name + " must be under anim root after ChairSit sample");
            }

            // MOrc_m000_m00_bh is 100% weighted on Bip01 (psk RAWWEIGHTS); Bone08..Bone25/Dummy*
            // carry no weights and hang off Bip01 Spine in the part skeleton, so they do not
            // drive the hair. The rendered hair follows Bip01_head through the root head proxy.
            Assert.AreSame(head, bhSmr.rootBone, "root-weighted MOrc _bh must use Bip01_head as rootBone");
            Transform bip01Slot = null;
            foreach (Transform bone in bhSmr.bones)
            {
                if (bone != null && bone.parent == head && bone.name.StartsWith("__headproxy_", System.StringComparison.Ordinal))
                    bip01Slot = bone;
            }
            Assert.IsNotNull(bip01Slot, "MOrc _bh Bip01 slot must bind to a head proxy under Bip01_head");

            Mesh bhMesh = bhSmr.sharedMesh;
            CopySkinMeshArrays(bhMesh, out Vector3[] verts, out BoneWeight[] bw, out Matrix4x4[] poses);
            Transform[] mappedBones = bhSmr.bones;
            var before = new Vector3[verts.Length];
            var headBefore = new Matrix4x4[verts.Length];
            for (int v = 0; v < verts.Length; v++)
            {
                before[v] = SkinVertex(verts[v], bw[v], mappedBones, poses);
                headBefore[v] = head.worldToLocalMatrix * Matrix4x4.Translate(before[v]);
            }

            sitClip.SampleAnimation(anim, sitClip.length * 0.2f);
            float moved = 0f;
            for (int v = 0; v < verts.Length; v++)
            {
                Vector3 after = SkinVertex(verts[v], bw[v], mappedBones, poses);
                moved = Mathf.Max(moved, Vector3.Distance(before[v], after));
                Vector3 expected = head.TransformPoint(headBefore[v].GetColumn(3));
                Assert.LessOrEqual(
                    Vector3.Distance(expected, after),
                    1e-3f,
                    "MOrc _bh vertex " + v + " must stay rigidly attached to Bip01_head during ChairSit");
            }
            Assert.Greater(moved, 1e-3f, "ChairSit resample should move the head");
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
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
            sync.CaptureAnimRestPose();

            const string partName = "FDarkElf_m000_m00_bh";
            InstantiatePartAndSync(model, partPrefab, partName, sync);

            Transform head = FindDeepChild(anim.transform, "Bip01_head");
            Assert.IsNotNull(head, "Bip01_head missing on FDarkElf anim");
            // Independent hair chain roots are owned proxies named __chain_<part>_hair01.
            Transform hairRest = FindMappedBoneOnBh(model, partName, ChainRootProxyName(partName, "hair01"));
            Assert.IsNotNull(hairRest, "hair01 chain root proxy missing after rest sync");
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

            Transform hairAnimated = FindMappedBoneOnBh(model, partName, ChainRootProxyName(partName, "hair01"));
            Assert.IsNotNull(hairAnimated, "hair01 chain root proxy missing after mid-clip sync");
            Assert.AreEqual(head, hairAnimated.parent, "hair01 should stay parented to head after mid-clip sync");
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

    static string ChainRootProxyName(string partName, string rootBoneName)
    {
        return "__chain_" + partName + "_" + rootBoneName;
    }

    static Vector3 SkinVertex(Vector3 v, BoneWeight bw, Transform[] bones, Matrix4x4[] poses)
    {
        Vector3 acc = Vector3.zero;
        if (bw.weight0 > 0f)
            acc += bw.weight0 * (bones[bw.boneIndex0].localToWorldMatrix * poses[bw.boneIndex0]).MultiplyPoint3x4(v);
        if (bw.weight1 > 0f)
            acc += bw.weight1 * (bones[bw.boneIndex1].localToWorldMatrix * poses[bw.boneIndex1]).MultiplyPoint3x4(v);
        if (bw.weight2 > 0f)
            acc += bw.weight2 * (bones[bw.boneIndex2].localToWorldMatrix * poses[bw.boneIndex2]).MultiplyPoint3x4(v);
        if (bw.weight3 > 0f)
            acc += bw.weight3 * (bones[bw.boneIndex3].localToWorldMatrix * poses[bw.boneIndex3]).MultiplyPoint3x4(v);
        return acc;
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
                sync.CaptureAnimRestPose();
            }
            catch (System.Exception ex)
            {
                failures.Add(actor + " CaptureAnimRestPose failed: " + ex.Message);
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

    /// <summary>Reads skin arrays without ModelImporter Read/Write (Editor MeshUtility snapshot).</summary>
    static void CopySkinMeshArrays(Mesh mesh, out Vector3[] verts, out BoneWeight[] boneWeights, out Matrix4x4[] bindposes)
    {
        Assert.IsNotNull(mesh);
        bindposes = mesh.bindposes;
        using Mesh.MeshDataArray dataArray = MeshUtility.AcquireReadOnlyMeshData(mesh);
        Assert.AreEqual(1, dataArray.Length, mesh.name);
        Mesh.MeshData data = dataArray[0];
        using var nativeVerts = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
        data.GetVertices(nativeVerts);
        verts = new Vector3[nativeVerts.Length];
        nativeVerts.CopyTo(verts);

        var boneWeightList = new List<BoneWeight>(data.vertexCount);
        mesh.GetBoneWeights(boneWeightList);
        boneWeights = boneWeightList.ToArray();
        Assert.AreEqual(verts.Length, boneWeights.Length, mesh.name + " bone weight count");
    }
}