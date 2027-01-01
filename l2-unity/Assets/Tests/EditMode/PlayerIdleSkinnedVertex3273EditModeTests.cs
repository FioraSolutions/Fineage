using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3273 — during idle <c>wait_Hand</c>, skinned body vertices must match analytical bind-space
/// skinning (and <see cref="SkinnedMeshRenderer.BakeMesh"/>) on every sample. Residual slip is the
/// meter/bind-pose defect that shows up as mesh jitter under GPU skinning.
/// </summary>
public sealed class PlayerIdleSkinnedVertex3273EditModeTests
{
    internal const float SkinnedVertexSlopM = 0.0015f;

    public static IEnumerable<CharacterRaceAnimation> AllPlayerProfiles()
    {
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
            yield return row.Profile;
    }

    [Test]
    public void Player_prefabs_skeleton_bones_have_unit_lossy_scale()
    {
        var failures = new List<string>();
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
        {
            string path = PlayerPrefabAssetPath(row);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                failures.Add(path + ": missing Player prefab");
                continue;
            }

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "click_area")
                        continue;
                    Vector3 s = t.lossyScale;
                    if (Mathf.Abs(s.x - 100f) < 0.5f || Mathf.Abs(s.x - 190f) < 0.5f)
                        failures.Add(path + " bone=" + RelativePath(instance.transform, t) + " lossyScale=" + s);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        if (failures.Count > 0)
            Assert.Fail("Player rigs with legacy skeleton scale (#3273 meter contract):\n" + string.Join("\n", failures));
    }

    [TestCaseSource(nameof(AllPlayerProfiles))]
    public void Idle_wait_hand_skinned_body_matches_bind_space(CharacterRaceAnimation profile)
    {
        Assert.IsTrue(PlayerLocomotionBodyCatalog.TryGet(profile, out PlayerLocomotionBodyCatalog.Row row));

        ResolveRigPaths(row, out string animPrefabPath, out string bodyFbx);

        GameObject animPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(animPrefabPath);
        Assert.IsNotNull(animPrefab, "missing anim prefab: " + animPrefabPath);

        GameObject bodyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bodyFbx);
        Assert.IsNotNull(bodyPrefab, "missing default body FBX: " + bodyFbx);

        string clipPath = "Assets/Resources/" + row.WaitHandClipResources + ".anim";
        AnimationClip waitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        Assert.IsNotNull(waitClip, "missing wait clip: " + clipPath);

        var rigRoot = new GameObject("rig_idle_vertex_" + profile);
        var baked = new Mesh();
        try
        {
            var model = new GameObject("model");
            model.transform.SetParent(rigRoot.transform, false);

            GameObject anim = Object.Instantiate(animPrefab);
            anim.name = profile + "_anim";
            anim.transform.SetParent(model.transform, false);
            anim.transform.localPosition = Vector3.zero;
            anim.transform.localRotation = Quaternion.identity;
            anim.transform.localScale = Vector3.one;

            var sync = anim.GetComponent<SkinnedMeshSync>();
            Assert.IsNotNull(sync, profile + " anim prefab missing SkinnedMeshSync");
            sync.CaptureAnimRestPose();

            string partName = Path.GetFileNameWithoutExtension(bodyFbx);
            GameObject part = Object.Instantiate(bodyPrefab);
            part.name = partName;
            part.transform.SetParent(model.transform, false);
            sync.SyncMesh();

            SkinnedMeshRenderer bodySmr = part.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(bodySmr, partName + " missing SkinnedMeshRenderer");
            Assert.IsNotNull(bodySmr.sharedMesh, partName + " missing mesh");
            Assert.Greater(bodySmr.sharedMesh.vertexCount, 0);

            float maxSlip = MeasureMaxSkinnedVertexSlip(anim, waitClip, bodySmr, baked);
            Assert.LessOrEqual(
                maxSlip,
                SkinnedVertexSlopM,
                profile + " wait_Hand analytical vs BakeMesh slip " + maxSlip
                + "m — bind-space / meter mismatch #3273");
        }
        finally
        {
            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(rigRoot);
        }
    }

    static string PlayerPrefabAssetPath(PlayerLocomotionBodyCatalog.Row row) =>
        "Assets/Resources/" + row.PlayerPrefabResources + ".prefab";

    static void ResolveRigPaths(PlayerLocomotionBodyCatalog.Row row, out string animPrefabPath, out string bodyFbx)
    {
        string clipAsset = "Assets/Resources/" + row.WaitHandClipResources + ".anim";
        string clipActorDir = Path.GetDirectoryName(Path.GetDirectoryName(clipAsset)?.Replace('\\', '/'));
        Assert.IsNotNull(clipActorDir);
        string clipFamilyDir = Path.GetDirectoryName(clipActorDir)?.Replace('\\', '/');
        Assert.IsNotNull(clipFamilyDir);
        string clipFamily = Path.GetFileName(clipFamilyDir);
        string actor = Path.GetFileName(clipActorDir);

        animPrefabPath = ResolveAnimSkeletonPrefabPath(clipActorDir, actor);
        Assert.IsNotNull(animPrefabPath, actor + " anim skeleton prefab missing");

        Assert.IsTrue(
            TryResolveModelsAssetDirectory(clipFamily, actor, out string modelsDir),
            actor + " Models/ directory missing (clip family " + clipFamily + ")");
        bodyFbx = DefaultUnderwearFbx(modelsDir, actor);
        Assert.IsNotNull(
            AssetDatabase.LoadAssetAtPath<GameObject>(bodyFbx),
            "missing default underwear FBX for " + actor + ": " + bodyFbx);
    }

    /// <summary>Same candidate order as retail anim nesting and <c>SkinnedMeshSyncPartBoneEditModeTests</c>.</summary>
    static string ResolveAnimSkeletonPrefabPath(string clipActorDir, string actor)
    {
        string[] candidates =
        {
            clipActorDir + "/" + actor + "_anim_player.prefab",
            clipActorDir + "/Models/anim/" + actor + "_anim_player.prefab",
            clipActorDir + "/Models/anim/" + actor + "_anim.prefab",
            clipActorDir + "/Models/anim/" + actor + "_anim_user.prefab",
            clipActorDir + "/" + actor + "_anim_user.prefab",
        };
        foreach (string path in candidates)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                return path;
        }
        return null;
    }

    static bool TryResolveModelsAssetDirectory(string clipFamily, string actor, out string modelsAssetDir)
    {
        const string animations = "Assets/Resources/Data/Animations";
        string underClip = $"{animations}/{clipFamily}/{actor}/Models";
        if (EditorAssetExists(underClip))
        {
            modelsAssetDir = underClip;
            return true;
        }

        string animationsDisk = Path.Combine(Application.dataPath, "Resources/Data/Animations");
        if (!Directory.Exists(animationsDisk))
        {
            modelsAssetDir = null;
            return false;
        }

        foreach (string packDir in Directory.GetDirectories(animationsDisk))
        {
            string candidate = Path.Combine(packDir, actor, "Models").Replace('\\', '/');
            string assetPath = "Assets" + candidate.Substring(Application.dataPath.Length);
            if (EditorAssetExists(assetPath))
            {
                modelsAssetDir = assetPath;
                return true;
            }
        }

        modelsAssetDir = null;
        return false;
    }

    static string DefaultUnderwearFbx(string modelsAssetDir, string actor)
    {
        string m000 = $"{modelsAssetDir}/{actor}_m000_u.fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(m000) != null)
            return m000;
        string m001 = $"{modelsAssetDir}/{actor}_m001_u.fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(m001) != null)
            return m001;
        string mUpper = $"{modelsAssetDir}/{actor}_M000_u.fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(mUpper) != null)
            return mUpper;
        return m001;
    }

    static bool EditorAssetExists(string assetsPath)
    {
        string disk = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, assetsPath);
        return File.Exists(disk) || Directory.Exists(disk);
    }

    internal static float MeasureMaxSkinnedVertexSlip(
        GameObject animRoot,
        AnimationClip clip,
        SkinnedMeshRenderer smr,
        Mesh bakedScratch)
    {
        int probeVertex = PickProbeVertex(smr.sharedMesh);
        float[] sampleFractions = { 0f, 0.12f, 0.25f, 0.4f, 0.55f, 0.7f, 0.85f, 1f };
        float maxSlip = 0f;
        for (int i = 0; i < sampleFractions.Length; i++)
        {
            clip.SampleAnimation(animRoot, clip.length * sampleFractions[i]);

            Vector3 analytical = EvaluateSkinnedVertexWorld(smr, probeVertex);
            smr.BakeMesh(bakedScratch);
            Vector3 unityBaked = smr.transform.TransformPoint(bakedScratch.vertices[probeVertex]);
            maxSlip = Mathf.Max(maxSlip, Vector3.Distance(analytical, unityBaked));
        }
        return maxSlip;
    }

    internal static List<SkinnedMeshRenderer> CollectProbeSkinnedRenderers(GameObject root)
    {
        var list = new List<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr == null || smr.sharedMesh == null || smr.sharedMesh.vertexCount == 0)
                continue;
            if (L2ActorMeshPolicy.IsSkeletonPlaceholder(smr.name))
                continue;
            list.Add(smr);
        }
        return list;
    }

    static int PickProbeVertex(Mesh mesh)
    {
        Vector3[] verts = mesh.vertices;
        int best = 0;
        float bestY = float.NegativeInfinity;
        for (int i = 0; i < verts.Length; i++)
        {
            if (verts[i].y > bestY)
            {
                bestY = verts[i].y;
                best = i;
            }
        }
        return best;
    }

    static Vector3 EvaluateSkinnedVertexWorld(SkinnedMeshRenderer smr, int vertexIndex)
    {
        Mesh mesh = smr.sharedMesh;
        Vector3 v = mesh.vertices[vertexIndex];
        BoneWeight bw = mesh.boneWeights[vertexIndex];
        Matrix4x4[] poses = mesh.bindposes;
        Transform[] bones = smr.bones;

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

    static string RelativePath(Transform root, Transform target)
    {
        var parts = new List<string>();
        for (Transform t = target; t != null && t != root; t = t.parent)
            parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}