using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class HydroBlastVertMeshEditModeTests
{
    private const string CaUcPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ca.uc";
    private const string CaPrefabPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ca/el_hydro_blast_ca.prefab";
    private const string TaPrefabPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ta/el_hydro_blast_ta.prefab";
    private const string CaWaterMatPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ca/VertMeshEmitter2.mat";
    private const string CaBubbleMatPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ca/SpriteEmitter6.mat";
    private const string TaWaterMatPath =
        "Assets/Resources/Data/Effects/el_hydro_blast_v1235/el_hydro_blast_ta/VertMeshEmitter0.mat";

    [Test]
    public void Parser_and_material_preserve_all_square_bracket_SizeScale_and_ColorScale_keys()
    {
        string rawText = File.ReadAllText(Path.Combine(Application.dataPath, "..", CaUcPath));
        int vmStart = rawText.IndexOf("Begin Object Class=VertMeshEmitter Name=VertMeshEmitter2", StringComparison.Ordinal);
        int vmEnd = rawText.IndexOf("End Object", vmStart, StringComparison.Ordinal);
        Assert.Greater(vmStart, -1);
        Assert.Greater(vmEnd, vmStart);
        string vmBlock = rawText.Substring(vmStart, vmEnd - vmStart);

        int rawSizeKeys = Regex.Matches(vmBlock, @"^\s*SizeScale[\(\[]\d+[\)\]]=", RegexOptions.Multiline).Count;
        int rawColorKeys = Regex.Matches(vmBlock, @"^\s*ColorScale[\(\[]\d+[\)\]]=", RegexOptions.Multiline).Count;
        Assert.AreEqual(8, rawSizeKeys, "water00 in el_hydro_blast_ca.uc must have 8 SizeScale keys");
        Assert.AreEqual(2, rawColorKeys, "water00 in el_hydro_blast_ca.uc must have 2 ColorScale keys");

        Assert.IsTrue(
            L2EffectUcEmitterParser.TryParseFile(CaUcPath, out List<UcEmitterDefinition> emitters, out string err),
            err);
        UcEmitterDefinition water = emitters.Find(e => e.EmitterName == "VertMeshEmitter2");
        Assert.IsNotNull(water);
        Assert.AreEqual(rawSizeKeys, water.SizeScaleKeys.Count, "Parsed SizeScale key count must match raw .uc");
        Assert.AreEqual(rawColorKeys, water.ColorScaleKeys.Count, "Parsed ColorScale key count must match raw .uc");
        Assert.AreEqual(0.5f, water.SizeScaleKeys[7].RelativeSize, 1e-4f, "Key 7 final shrink must be preserved");

        Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(CaWaterMatPath);
        Assert.IsNotNull(waterMat);
        Assert.AreEqual(8f, waterMat.GetFloat("_SizeKeyCount"), 1e-3f, "Material must store all 8 SizeScale keys");
        Vector4 k0 = waterMat.GetVector("_SizeKey0");
        Vector4 k7 = waterMat.GetVector("_SizeKey7");
        Assert.AreEqual(0.0f, k0.x, 1e-4f);
        Assert.AreEqual(0.5f, k0.y, 1e-4f);
        Assert.AreEqual(1.0f, k7.x, 1e-4f);
        Assert.AreEqual(0.5f, k7.y, 1e-4f);
    }

    [TestCase("water00", 103, 31)]
    [TestCase("Water01", 17, 31)]
    public void VertMesh_frame_bank_matches_base_mesh_vertex_count_and_frame0_positions(
        string meshName, int expectedWedges, int expectedFrames)
    {
        L2VertMeshFrameBank bank = L2EffectGeneratorMaterialConfigurator.TryLoadVertMeshFrameBank(meshName);
        Assert.IsNotNull(bank, "Missing L2VertMeshFrameBank for " + meshName);
        Assert.IsNotNull(bank.baseMesh, "Missing baseMesh for " + meshName);
        Assert.IsNotNull(bank.framePositionTex, "Missing framePositionTex for " + meshName);

        Assert.AreEqual(expectedWedges, bank.vertCount, "bank.vertCount must equal wedge count");
        Assert.AreEqual(expectedWedges, bank.baseMesh.vertexCount, "mesh.vertexCount must match bank.vertCount");
        Assert.AreEqual(expectedWedges, bank.framePositionTex.width, "VAT width must match mesh.vertexCount");
        Assert.AreEqual(expectedFrames, bank.frameCount, "bank.frameCount");
        Assert.AreEqual(expectedFrames, bank.framePositionTex.height, "VAT height must match frameCount");
        Assert.AreEqual(30f, bank.sequenceRate, 1e-3f, "AnimSeq Rate from LineageEffectMeshes.ukx");
        Assert.AreEqual(1f, bank.worldCalibration, 1e-3f, "Interlude VertMesh K must match L2Fx_UcPositionToUnityMeters (1.0)");

        Vector3[] meshVerts = ReadMeshVerticesNonReadableSafe(bank.baseMesh);
        for (int v = 0; v < bank.vertCount; v++)
        {
            Vector3 f0Ue = bank.SamplePositionUu(0, v);
            Vector3 expectedUnity = new Vector3(f0Ue.x, f0Ue.z, f0Ue.y) * L2WorldUnits.UuToUnity;
            Assert.AreEqual(expectedUnity.x, meshVerts[v].x, 1e-3f, meshName + " vert " + v + " X mismatch");
            Assert.AreEqual(expectedUnity.y, meshVerts[v].y, 1e-3f, meshName + " vert " + v + " Y mismatch");
            Assert.AreEqual(expectedUnity.z, meshVerts[v].z, 1e-3f, meshName + " vert " + v + " Z mismatch");
        }
    }

    [Test]
    public void Hydro_blast_ca_and_ta_prefabs_and_materials_are_properly_configured()
    {
        GameObject caPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CaPrefabPath);
        Assert.IsNotNull(caPrefab);
        MeshFilter waterFilter = FindMeshFilterContaining(caPrefab, "water");
        Assert.IsNotNull(waterFilter, "water MeshFilter not found in el_hydro_blast_ca");
        Assert.IsNotNull(waterFilter.sharedMesh, "water sharedMesh is null");
        Assert.AreNotEqual("Quad", waterFilter.sharedMesh.name, "water must NOT fall back to Quad");
        Assert.AreEqual(103, waterFilter.sharedMesh.vertexCount, "water must use water00 103-wedge mesh");

        Material caWaterMat = AssetDatabase.LoadAssetAtPath<Material>(CaWaterMatPath);
        Assert.IsNotNull(caWaterMat);
        Assert.AreEqual(1f, caWaterMat.GetFloat("_VertMeshAnimEnable"), 1e-3f);
        Assert.AreEqual(31f, caWaterMat.GetFloat("_VertMeshFrameCount"), 1e-3f);
        Assert.AreEqual(30f, caWaterMat.GetFloat("_VertMeshSeqRate"), 1e-3f);
        Assert.AreEqual(1f, caWaterMat.GetFloat("_L2FxWorldCalibration"), 1e-3f);
        Assert.IsNotNull(caWaterMat.GetTexture("_MainTex"), "water00 _MainTex must be set");
        Assert.AreEqual("fx_m_t0097", caWaterMat.GetTexture("_MainTex").name);
        Assert.IsNotNull(caWaterMat.GetTexture("_VertMeshFramePosTex"), "water00 VAT must be bound");
        Assert.AreEqual((float)BlendMode.SrcAlpha, caWaterMat.GetFloat("_SrcBlend"), 1e-3f);
        Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, caWaterMat.GetFloat("_DstBlend"), 1e-3f);
        Assert.AreEqual((float)CullMode.Off, caWaterMat.GetFloat("_Cull"), 1e-3f);

        Material bubbleMat = AssetDatabase.LoadAssetAtPath<Material>(CaBubbleMatPath);
        Assert.IsNotNull(bubbleMat);
        Assert.AreEqual(1f, bubbleMat.GetFloat("_FullTlsShape"), 1e-3f,
            "SpriteEmitter6 (Bubble) with StartLocationShape=2 must have _FullTlsShape=1");

        GameObject taPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TaPrefabPath);
        Assert.IsNotNull(taPrefab);
        MeshFilter taWaterFilter = FindMeshFilterWithVertCount(taPrefab, 17);
        Assert.IsNotNull(taWaterFilter, "Water01 (17-wedge) MeshFilter not found in el_hydro_blast_ta");
        Assert.AreNotEqual("Quad", taWaterFilter.sharedMesh.name);

        Material taWaterMat = AssetDatabase.LoadAssetAtPath<Material>(TaWaterMatPath);
        Assert.IsNotNull(taWaterMat);
        Assert.AreEqual(1f, taWaterMat.GetFloat("_VertMeshAnimEnable"), 1e-3f);
        Assert.AreEqual(31f, taWaterMat.GetFloat("_VertMeshFrameCount"), 1e-3f);
        Assert.IsNotNull(taWaterMat.GetTexture("_MainTex"));
        Assert.AreEqual("fx_m_t0097", taWaterMat.GetTexture("_MainTex").name);
        Assert.AreEqual((float)BlendMode.SrcAlpha, taWaterMat.GetFloat("_SrcBlend"), 1e-3f);
        Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, taWaterMat.GetFloat("_DstBlend"), 1e-3f);
        Assert.AreEqual((float)CullMode.Off, taWaterMat.GetFloat("_Cull"), 1e-3f);
    }

    [Test]
    public void MeshSpin_yaw_matches_ConvertRotToUnity_sign_and_adds_with_actor_RotPerSecond()
    {
        string meshSpinPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/Skills/Common/Decompile_Common/L2FxMeshSpin.hlsl");
        string meshSpin = File.ReadAllText(meshSpinPath);
        StringAssert.DoesNotContain("pitchYawRollRadians * float3(1.0, -1.0, 1.0)", meshSpin,
            "L2FxMeshSpin must not negate StartSpin yaw (breaks static meshes with fixed yaw)");
        StringAssert.DoesNotContain("-pitchYawRollRadians", meshSpin);

        string meshPassPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/Skills/Common/MeshEmitter/L2FxUnifiedMeshEmitter.Pass.hlsl");
        string meshPass = File.ReadAllText(meshPassPath);
        StringAssert.Contains("spinRateMesh.x = -spinRateMesh.x", meshPass,
            "Regular (_TransformMode=0) SpinParticles must invert yaw spin rate only");

        Vector3 actorUnityEulerPerSec = VectorUtils.ConvertRotToUnity(new Vector3(0f, -30000f, 0f));
        float actorRevPerSec = actorUnityEulerPerSec.y / 360f;
        Assert.AreEqual(-30000f / 65536f, actorRevPerSec, 1e-4f);

        float dt = 0.1f;
        float spinRateRevPerSec = -0.2f;
        float effectiveSpinRevPerSec = -spinRateRevPerSec;
        float emitterYawRad = effectiveSpinRevPerSec * 2f * Mathf.PI * dt;
        Vector3 emitterRotated = new Vector3(Mathf.Cos(emitterYawRad), 0f, Mathf.Sin(emitterYawRad));
        Vector3 actorRotated = Quaternion.Euler(0f, actorUnityEulerPerSec.y * dt, 0f) * Vector3.right;

        Assert.Greater(emitterRotated.z, 0f, "Negated yaw spin rate must rotate Unity +X toward +Z (CCW)");
        Assert.Greater(actorRotated.z, 0f, "Negative UE actor yaw must rotate Unity +X toward +Z (CCW)");

        Vector3 combined = Quaternion.Euler(0f, actorUnityEulerPerSec.y * dt, 0f) * emitterRotated;
        float combinedAngleDeg = -Mathf.Atan2(combined.z, combined.x) * Mathf.Rad2Deg;
        float combinedRevPerSec = (combinedAngleDeg / 360f) / dt;
        Assert.AreEqual(actorRevPerSec - 0.2f, combinedRevPerSec, 1e-3f,
            "Actor yaw (-0.458 rev/s) and emitter yaw (-0.2 rev/s) must add to -0.658 rev/s");
    }

    private static Vector3[] ReadMeshVerticesNonReadableSafe(Mesh mesh)
    {
        Assert.IsNotNull(mesh);
        if (mesh.isReadable)
            return mesh.vertices;

        using Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh);
        Assert.AreEqual(1, dataArray.Length);
        using var verts = new NativeArray<Vector3>(dataArray[0].vertexCount, Allocator.Temp);
        dataArray[0].GetVertices(verts);
        return verts.ToArray();
    }

    private static MeshFilter FindMeshFilterContaining(GameObject root, string namePart)
    {
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i].gameObject.name.IndexOf(namePart, StringComparison.OrdinalIgnoreCase) >= 0)
                return filters[i];
        }
        return null;
    }

    private static MeshFilter FindMeshFilterWithVertCount(GameObject root, int vertCount)
    {
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i].sharedMesh != null && filters[i].sharedMesh.vertexCount == vertCount)
                return filters[i];
        }
        return null;
    }
}
