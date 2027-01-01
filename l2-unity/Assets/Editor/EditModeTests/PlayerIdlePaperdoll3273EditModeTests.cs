using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3273 — bind-space idle check on the production paperdoll path
/// (<see cref="CharacterBuilder"/>, <see cref="UserGear.Initialize"/>, starter armor, face/hair).
/// </summary>
public sealed class PlayerIdlePaperdoll3273EditModeTests
{
    const float SkinnedVertexSlopM = 0.0015f;

    ItemTable _items;
    ModelTable _models;
    ItemTable _savedItems;
    ModelTable _savedModels;
    GameObject _builderHost;
    CharacterBuilder _builder;

    [SetUp]
    public void SetUp()
    {
        _savedItems = TablePacketServices.Items;
        _savedModels = TablePacketServices.Models;
        _items = new ItemTable();
        _items.Initialize();
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(items: _items, models: _models);
        ObjectPoolPacketServices.Bind(pool: null);

        _builderHost = new GameObject("paperdoll-3273-builder");
        _builder = _builderHost.AddComponent<CharacterBuilder>();
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.Bind(items: _savedItems, models: _savedModels);
        ObjectPoolPacketServices.Bind(pool: null);
        if (_builderHost != null)
            Object.DestroyImmediate(_builderHost);
    }

    public static IEnumerable<CharacterRaceAnimation> AllPlayerProfiles()
    {
        foreach (PlayerLocomotionBodyCatalog.Row row in PlayerLocomotionBodyCatalog.AllRows())
            yield return row.Profile;
    }

    [TestCaseSource(nameof(AllPlayerProfiles))]
    public void Idle_wait_hand_player_paperdoll_matches_bind_space(CharacterRaceAnimation profile)
    {
        Assert.IsTrue(PlayerLocomotionBodyCatalog.TryGet(profile, out PlayerLocomotionBodyCatalog.Row row));

        var appearance = new PlayerAppearance { Face = 0, HairStyle = 0, HairColor = 0 };
        GameObject entity = _builder.BuildCharacterBaseInterlude(profile, appearance, EntityType.Player);
        Assert.IsNotNull(entity, profile + " Player container missing");

        var baked = new Mesh();
        try
        {
            UserGear gear = entity.GetComponent<UserGear>();
            Assert.IsNotNull(gear, profile + " Player missing UserGear");
            gear.Initialize(-1, profile);
            CharacterDefaultEquipment.EquipStarterGear(gear, appearance);
            _builder.AttachFaceAndHair(gear, profile, appearance);

            SkinnedMeshSync sync = entity.GetComponentInChildren<SkinnedMeshSync>(true);
            Assert.IsNotNull(sync, profile + " missing SkinnedMeshSync");
            GameObject animRoot = sync.gameObject;

            string clipPath = "Assets/Resources/" + row.WaitHandClipResources + ".anim";
            AnimationClip waitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            Assert.IsNotNull(waitClip, "missing wait clip: " + clipPath);

            List<SkinnedMeshRenderer> smrs = CollectProbeSkinnedRenderers(entity);
            Assert.Greater(smrs.Count, 0, profile + " paperdoll produced no probe SMRs");

            float worstSlip = 0f;
            string worstPart = null;
            foreach (SkinnedMeshRenderer smr in smrs)
            {
                float slip = MeasureMaxSkinnedVertexSlip(animRoot, waitClip, smr, baked);
                if (slip > worstSlip)
                {
                    worstSlip = slip;
                    worstPart = smr.name;
                }
            }

            Assert.LessOrEqual(
                worstSlip,
                SkinnedVertexSlopM,
                profile + " paperdoll worst part=" + worstPart + " slip " + worstSlip
                + "m on wait_Hand — bind-space / meter mismatch #3273");
        }
        finally
        {
            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(entity);
        }
    }

    static List<SkinnedMeshRenderer> CollectProbeSkinnedRenderers(GameObject root)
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

    static float MeasureMaxSkinnedVertexSlip(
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
}