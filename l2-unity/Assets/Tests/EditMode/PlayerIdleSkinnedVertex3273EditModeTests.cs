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
    const float SkinnedVertexSlopM = 0.0015f;

    static readonly CharacterRaceAnimation[] IdleVertexProbeRaces =
    {
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.MFighter,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.MOrc,
    };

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

    [TestCaseSource(nameof(IdleVertexProbeRaces))]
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

            int probeVertex = PickProbeVertex(bodySmr.sharedMesh);

            float[] sampleFractions = { 0f, 0.12f, 0.25f, 0.4f, 0.55f, 0.7f, 0.85f, 1f };
            float maxSlip = 0f;
            for (int i = 0; i < sampleFractions.Length; i++)
            {
                waitClip.SampleAnimation(anim, waitClip.length * sampleFractions[i]);

                Vector3 analytical = EvaluateSkinnedVertexWorld(bodySmr, probeVertex);
                bodySmr.BakeMesh(baked);
                Vector3 unityBaked = bodySmr.transform.TransformPoint(baked.vertices[probeVertex]);
                maxSlip = Mathf.Max(maxSlip, Vector3.Distance(analytical, unityBaked));
            }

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
        string clipResource = row.WaitHandClipResources;
        string clipAsset = "Assets/Resources/" + clipResource + ".anim";
        string clipsDir = Path.GetDirectoryName(clipAsset)?.Replace('\\', '/');
        Assert.IsNotNull(clipsDir);
        string raceDir = Path.GetDirectoryName(clipsDir)?.Replace('\\', '/');
        Assert.IsNotNull(raceDir);
        string actor = Path.GetFileName(raceDir);
        animPrefabPath = raceDir + "/" + actor + "_anim_player.prefab";
        bodyFbx = DefaultUnderwearFbx(raceDir, actor);
    }

    static string DefaultUnderwearFbx(string raceDir, string actor)
    {
        string models = raceDir + "/Models";
        string m000 = $"{models}/{actor}_m000_u.fbx";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(m000) != null)
            return m000;
        return $"{models}/{actor}_m001_u.fbx";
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