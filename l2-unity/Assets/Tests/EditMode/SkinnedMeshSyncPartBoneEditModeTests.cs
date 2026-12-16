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

            if (!TryLoadAnimSkeletonPrefab(layout.FamilyFolder, actor, out GameObject animPrefab, out string expectedPrefabPath))
            {
                failures.Add(actor + ": missing anim skeleton prefab at MeterRig path " + expectedPrefabPath);
                continue;
            }

            string modelsDir = actorDir + "/Models";
            if (!Directory.Exists(modelsDir))
            {
                failures.Add(actor + ": missing Models at " + modelsDir);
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