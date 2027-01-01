using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// MeshEmitter SizeScale key 0 is authored in .uc (RelativeTime may be 0).
/// Sprite emitters keep L2Fx_SampleSizeScale implicit start at scale 1.0 when the first key time is &gt; 0.
/// Refs #2860 (Ice Dagger icicle oversize at spawn).
/// </summary>
public sealed class MeshSizeScaleAuthoredKeyZeroEditModeTests
{
    private const string MeshSizeScaleHlsl =
        "Assets/Resources/Data/Shaders/Skills/Common/Decompile_Common/L2FxMeshSizeScale.hlsl";
    private const string EmitterSpawnHlsl =
        "Assets/Resources/Data/Shaders/Skills/Common/L2FxEmitterSpawn.hlsl";
    private const string IcicleMatPath =
        "Assets/Resources/Data/Effects/el_ice_dagger_v1237/el_ice_dagger_pr/MeshEmitter3.mat";

    [Test]
    public void Mesh_scalar_helpers_sample_via_L2Fx_MeshSampleSizeScale_not_sprite_primitive()
    {
        string src = ReadRepoFile(MeshSizeScaleHlsl);
        StringAssert.Contains("float3 L2Fx_MeshSampleSizeScale(", src);
        StringAssert.Contains("if (abs(nextT) <= 1e-6)", src);
        StringAssert.Contains("return L2Fx_MeshSampleSizeScale(", src);
        Assert.IsFalse(
            src.Contains("return L2Fx_SampleSizeScale("),
            "L2FxMeshSizeScale facade must not call sprite SizeScale sampler");
    }

    [Test]
    public void Sprite_primitive_still_uses_implicit_one_at_life_zero_when_first_key_time_positive()
    {
        Assert.AreEqual(
            1f,
            SampleSpriteSizeScale(0f, 1u, new[] { 0.2f }, new[] { 0.05f }),
            1e-5f,
            "L2Fx_SampleSizeScale unchanged for sprite implicit start");
    }

    [Test]
    public void Sprite_primitive_still_returns_implicit_one_when_authored_key_time_is_zero()
    {
        Assert.AreEqual(
            1f,
            SampleSpriteSizeScale(0f, 1u, new[] { 0f }, new[] { 0.05f }),
            1e-5f,
            "documented sprite degenerate key-at-zero path (mesh uses L2Fx_MeshSampleSizeScale instead)");
    }

    [Test]
    public void Mesh_sampler_at_life_zero_returns_authored_value_when_times0_is_zero()
    {
        float mul = SampleMeshSizeScale(0f, 2u, new[] { 0f, 1f }, new[] { 0.05f, 1.35f });
        Assert.AreEqual(0.05f, mul, 1e-5f);
    }

    [Test]
    public void Mesh_sampler_at_life_zero_returns_implicit_one_when_times0_is_positive()
    {
        float mul = SampleMeshSizeScale(0f, 2u, new[] { 0.1f, 1f }, new[] { 0.05f, 1.35f });
        Assert.AreEqual(1f, mul, 1e-5f);
    }

    [Test]
    public void Ice_dagger_icicle_material_first_size_key_starts_at_zero_time()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(IcicleMatPath);
        Assert.IsNotNull(mat, "missing baked icicle material " + IcicleMatPath);
        Assert.IsTrue(mat.HasProperty("_SizeKey0"), mat.name + " missing _SizeKey0");
        Vector4 key0 = mat.GetVector("_SizeKey0");
        Assert.AreEqual(0f, key0.x, 1e-4f, "icicle SizeScale(0) RelativeTime");
        Assert.AreEqual(0.05f, key0.y, 1e-4f, "icicle SizeScale(0) RelativeSize");

        float[] times = ReadEightKeys(mat);
        float[] values = ReadEightValues(mat);
        uint keyCount = (uint)Mathf.RoundToInt(mat.GetFloat("_SizeKeyCount"));
        float atBirth = SampleMeshSizeScale(0f, keyCount, times, values);
        Assert.AreEqual(0.05f, atBirth, 1e-4f, "shader must not blow icicle to implicit scale 1.0 at spawn");
        Assert.AreEqual(
            1f,
            SampleSpriteSizeScale(0f, keyCount, times, values),
            1e-4f,
            "pre-fix sprite sampler would have overscaled icicle");
    }

    [Test]
    public void Emitter_spawn_hlsl_still_exposes_sprite_L2Fx_SampleSizeScale()
    {
        string src = ReadRepoFile(EmitterSpawnHlsl);
        StringAssert.Contains("float3 L2Fx_SampleSizeScale(", src);
    }

    private static float[] ReadEightKeys(Material mat)
    {
        var times = new float[8];
        for (int i = 0; i < 8; i++)
        {
            string prop = "_SizeKey" + i;
            if (!mat.HasProperty(prop))
            {
                Debug.LogError("[MeshSizeScale] material " + mat.name + " missing shader property " + prop);
                times[i] = 999f;
                continue;
            }

            times[i] = mat.GetVector(prop).x;
        }

        return times;
    }

    private static float[] ReadEightValues(Material mat)
    {
        var values = new float[8];
        for (int i = 0; i < 8; i++)
        {
            string prop = "_SizeKey" + i;
            if (!mat.HasProperty(prop))
            {
                Debug.LogError("[MeshSizeScale] material " + mat.name + " missing shader property " + prop);
                values[i] = 1f;
                continue;
            }

            values[i] = mat.GetVector(prop).y;
        }

        return values;
    }

    // Mirrors L2Fx_SampleSizeScale in L2FxEmitterSpawn.hlsl (sprite emitters).
    private static float SampleSpriteSizeScale(float lifeNorm, uint count, float[] times, float[] values)
    {
        if (count == 0)
            return 1f;

        float sp = Frac(lifeNorm);
        uint idx = 0;
        while (idx < count && times[idx] < sp)
            idx++;

        float prevS;
        float prevT;
        float nextS;
        float nextT;

        if (idx == 0)
        {
            prevS = 1f;
            prevT = 0f;
            nextS = values[0];
            nextT = times[0];
        }
        else
        {
            prevS = values[idx - 1];
            prevT = times[idx - 1];
            nextS = idx < count ? values[idx] : prevS;
            nextT = idx < count ? times[idx] : prevT + 1e-4f;
        }

        if (Mathf.Abs(nextT - prevT) < 1e-4f)
            return prevS;

        float ts = (sp - prevT) / (nextT - prevT);
        return Mathf.Lerp(prevS, nextS, ts);
    }

    // Mirrors L2Fx_MeshSampleSizeScale in L2FxMeshSizeScale.hlsl (mesh emitters).
    private static float SampleMeshSizeScale(float lifeNorm, uint count, float[] times, float[] values)
    {
        if (count == 0)
            return 1f;

        float sp = Frac(lifeNorm);
        uint idx = 0;
        while (idx < count && times[idx] < sp)
            idx++;

        float prevS;
        float prevT;
        float nextS;
        float nextT;

        if (idx == 0)
        {
            prevS = 1f;
            prevT = 0f;
            nextS = values[0];
            nextT = times[0];
            if (Mathf.Abs(nextT) <= 1e-6f)
                return nextS;
        }
        else
        {
            prevS = values[idx - 1];
            prevT = times[idx - 1];
            nextS = idx < count ? values[idx] : prevS;
            nextT = idx < count ? times[idx] : prevT + 1e-4f;
        }

        if (Mathf.Abs(nextT - prevT) < 1e-4f)
            return prevS;

        float ts = (sp - prevT) / (nextT - prevT);
        return Mathf.Lerp(prevS, nextS, ts);
    }

    private static float SampleMeshSizeScale(float lifeNorm, int count, float[] times, float[] values) =>
        SampleMeshSizeScale(lifeNorm, (uint)count, times, values);

    private static float Frac(float x) => x - Mathf.Floor(x);

    private static string ReadRepoFile(string assetsRelativePath) =>
        File.ReadAllText(Path.Combine(Application.dataPath, "..", assetsRelativePath));
}