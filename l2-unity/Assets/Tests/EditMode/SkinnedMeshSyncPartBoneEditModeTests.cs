using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            string actorDir = Path.Combine(AnimRootDisk, layout.FamilyFolder, actor);
            if (!Directory.Exists(actorDir))
            {
                failures.Add(actor + ": missing actor directory " + actorDir);
                continue;
            }

            GameObject animPrefab = LoadAnimSkeletonPrefab(layout.FamilyFolder, actor);
            if (animPrefab == null)
            {
                failures.Add(actor + ": no anim skeleton prefab under " + actorDir);
                continue;
            }

            string modelsDir = actorDir + "/Models";
            if (!Directory.Exists(modelsDir))
            {
                failures.Add(actor + ": missing Models at " + modelsDir);
                continue;
            }

            foreach (string fbxPath in PartMeshFbxPaths(modelsDir, actor))
            {
                if (!IsPlayerPartMesh(Path.GetFileNameWithoutExtension(fbxPath), actor))
                    continue;
                try
                {
                    AssertPartFbxBindsToAnimSkeleton(actor, animPrefab, fbxPath);
                }
                catch (SkinnedMeshBoneBindingException ex)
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

    static void AssertPartFbxBindsToAnimSkeleton(string actor, GameObject animPrefab, string fbxAssetPath)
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
            Assert.IsNotNull(sync, actor + " anim prefab missing SkinnedMeshSync");

            GameObject part = AssetDatabase.LoadAssetAtPath<GameObject>(fbxAssetPath);
            Assert.IsNotNull(part, "missing part FBX " + fbxAssetPath);
            GameObject partInst = Object.Instantiate(part);
            partInst.name = Path.GetFileNameWithoutExtension(fbxAssetPath);
            partInst.transform.SetParent(model.transform, false);

            sync.SyncMesh();

            Transform animRoot = sync.transform;
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || L2ActorMeshPolicy.IsSkeletonPlaceholder(smr.name))
                    continue;
                if (!smr.transform.IsChildOf(model.transform) || smr.transform.IsChildOf(animRoot))
                    continue;

                Transform[] bones = smr.bones;
                if (bones == null || bones.Length == 0)
                    continue;

                for (int i = 0; i < bones.Length; i++)
                {
                    Transform bone = bones[i];
                    if (bone == null)
                        Assert.Fail(actor + " " + fbxAssetPath + " smr=" + smr.name + " bone index " + i + " is null after sync");
                    Assert.IsTrue(
                        bone.IsChildOf(animRoot),
                        actor + " " + fbxAssetPath + " smr=" + smr.name + " bone=" + bone.name
                        + " is not under anim root " + animRoot.name);
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(rigRoot);
        }
    }

    static GameObject LoadAnimSkeletonPrefab(string familyFolder, string actor)
    {
        string actorAssets = AnimRootAssets + "/" + familyFolder + "/" + actor;
        string[] candidates =
        {
            actorAssets + "/Models/anim/" + actor + "_anim_user.prefab",
            actorAssets + "/Models/anim/" + actor + "_anim_player.prefab",
            actorAssets + "/" + actor + "_anim_user.prefab",
            actorAssets + "/" + actor + "_anim_player.prefab",
        };
        for (int i = 0; i < candidates.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(candidates[i]);
            if (prefab != null)
                return prefab;
        }
        return null;
    }

    static IEnumerable<string> PartMeshFbxPaths(string modelsDir, string actor)
    {
        foreach (string file in Directory.GetFiles(modelsDir, "*.fbx", SearchOption.AllDirectories))
        {
            string normalised = file.Replace('\\', '/');
            if (normalised.Contains("/anim/", System.StringComparison.OrdinalIgnoreCase))
                continue;
            if (normalised.Contains("/anim\\", System.StringComparison.OrdinalIgnoreCase))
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