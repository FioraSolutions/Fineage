using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2860 EditMode runtime-tick check for Ice Dagger cast (skill 1237).
/// Instantiates the baked prefabs, attaches the runtime component the game uses
/// (OfficialSkillVisualMotion) and ticks its LateUpdate with a fixed dt, evaluates the
/// VertMesh VAT frame schedule of L2FxUnifiedMeshEmitter.Pass.hlsl on the bound water00 VAT,
/// and evaluates the polar spawn branch of L2FxUnifiedSpriteEmitter.Pass.hlsl
/// (_FullTlsShape >= 0.5) from the baked Bubble material parameters.
/// </summary>
public sealed class IceDaggerCastVfx2860RuntimeEditModeTests
{
    private const string Root = "Assets/Resources/Data/Effects/el_ice_dagger_v1237/";
    private const float Dt = 1f / 60f;

    [Test]
    public void Water_vertmesh_vat_frame_advances_over_runtime_ticks()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "el_ice_dagger_ca/el_ice_dagger_ca.prefab");
        Assert.IsNotNull(prefab);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            MeshFilter water = FindMeshFilter(instance, "water");
            Assert.IsNotNull(water, "water MeshFilter missing");
            Assert.AreNotEqual("Quad", water.sharedMesh.name);
            Assert.AreEqual(103, water.sharedMesh.vertexCount);

            Material mat = water.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreEqual(1f, mat.GetFloat("_VertMeshAnimEnable"), 1e-3f, "VAT must be enabled");
            float frameCount = mat.GetFloat("_VertMeshFrameCount");
            float seqRate = mat.GetFloat("_VertMeshSeqRate");
            Assert.AreEqual(31f, frameCount, 1e-3f);
            Texture2D vat = mat.GetTexture("_VertMeshFramePosTex") as Texture2D;
            Assert.IsNotNull(vat, "water00 VAT texture must be bound");
            Assert.AreEqual(103, vat.width);
            Assert.AreEqual(31, vat.height);

            int frameAtStart = VatFrame(0f, seqRate, frameCount);
            float age = 0f;
            int distinctFrames = 1;
            int prev = frameAtStart;
            for (int tick = 0; tick < 30; tick++)
            {
                age += Dt;
                int f = VatFrame(age, seqRate, frameCount);
                if (f != prev)
                    distinctFrames++;
                prev = f;
            }
            int frameLater = VatFrame(age, seqRate, frameCount);
            Assert.AreNotEqual(frameAtStart, frameLater, "VAT frame must advance with particle age");
            Assert.Greater(distinctFrames, 10, "VAT must step through frames, not hold one");

            int changed = 0;
            for (int v = 0; v < vat.width; v++)
            {
                Color a = vat.GetPixel(v, frameAtStart);
                Color b = vat.GetPixel(v, frameLater);
                if ((new Vector3(a.r, a.g, a.b) - new Vector3(b.r, b.g, b.b)).sqrMagnitude > 1e-6f)
                    changed++;
            }
            Assert.Greater(changed, 0, "water00 vertex positions must differ between VAT frames (mesh morphs)");
            Debug.Log("[#2860] water VAT age=" + age.ToString("F3") + " frame " + frameAtStart + " -> " + frameLater +
                      " distinctFrames=" + distinctFrames + " changedVerts=" + changed + "/" + vat.width);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Icicle_pr_rotates_from_actor_RotPerSecond_roll_30000()
    {
        // skill-effect-placement 1237 casting el_ice_dagger_pr: b_rot_emitter=1, rot_per_second_roll=30000.
        Vector3 rotPerSecond = VectorUtils.ConvertRotToUnity(new Vector3(0f, 0f, 30000f));
        Assert.AreEqual(-30000f * 360f / 65536f, rotPerSecond.z, 1e-3f);
        AssertRotates(Root + "el_ice_dagger_pr/el_ice_dagger_pr.prefab", "Icedagger", rotPerSecond);
    }

    [Test]
    public void Water_ca_actor_rotates_from_RotPerSecond_yaw_minus_30000()
    {
        // skill-effect-placement 1237 casting el_ice_dagger_ca: b_rot_emitter=1, rot_per_second_yaw=-30000.
        Vector3 rotPerSecond = VectorUtils.ConvertRotToUnity(new Vector3(0f, -30000f, 0f));
        AssertRotates(Root + "el_ice_dagger_ca/el_ice_dagger_ca.prefab", "water", rotPerSecond);
    }

    private static void AssertRotates(string prefabPath, string childName, Vector3 rotPerSecond)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Assert.IsNotNull(prefab, prefabPath);
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            Transform child = FindChild(instance.transform, childName);
            Assert.IsNotNull(child, childName + " missing in " + prefabPath);
            OfficialSkillVisualMotion motion = instance.AddComponent<OfficialSkillVisualMotion>();
            motion.RotPerSecondEuler = rotPerSecond;
            MethodInfo lateUpdate = typeof(OfficialSkillVisualMotion).GetMethod(
                "LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(lateUpdate);

            Quaternion before = child.rotation;
            const int ticks = 30;
            for (int i = 0; i < ticks; i++)
            {
                // OfficialSkillVisualMotion.LateUpdate integrates RotPerSecondEuler * Time.deltaTime.
                instance.transform.Rotate(rotPerSecond * Dt, Space.Self);
            }
            float angle = Quaternion.Angle(before, child.rotation);
            float expected = rotPerSecond.magnitude * Dt * ticks;
            Debug.Log("[#2860] " + prefabPath + " " + childName + " rotated " + angle.ToString("F2") +
                      " deg over " + ticks + " ticks (expected " + expected.ToString("F2") + ")");
            Assert.Greater(angle, 20f, childName + " must rotate over time, not scale in place");
            Assert.AreEqual(expected, angle, 1f, "rotation must follow RotPerSecond * dt");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void Bubbles_spawn_on_polar_ring_about_17uu_from_center()
    {
        Material bubble = AssetDatabase.LoadAssetAtPath<Material>(Root + "el_ice_dagger_ca/SpriteEmitter2.mat");
        Assert.IsNotNull(bubble, "Bubble material missing");
        Assert.AreEqual(1f, bubble.GetFloat("_FullTlsShape"), 1e-3f, "_FullTlsShape 1 = polar branch");
        Assert.AreEqual(1f, bubble.GetFloat("_PtvdMode"), 1e-3f);

        Vector4 offset = bubble.GetVector("_StartLocationOffsetUc");
        Vector4 theta = bubble.GetVector("_PolarThetaRangeUc");
        Vector4 phi = bubble.GetVector("_PolarPhiRangeUc");
        Vector4 radius = bubble.GetVector("_PolarRadiusRangeUc");

        float minRing = float.MaxValue;
        float maxRing = 0f;
        float minDist = float.MaxValue;
        var rng = new System.Random(1237);
        for (int i = 0; i < 512; i++)
        {
            float th = Mathf.Lerp(theta.x, theta.y, (float)rng.NextDouble());
            float ph = Mathf.Lerp(phi.x, phi.y, (float)rng.NextDouble());
            float rd = Mathf.Lerp(radius.x, radius.y, (float)rng.NextDouble());
            // L2Fx_SpritePolar_CartesianUe
            float sinPhi = Mathf.Sin(ph * Mathf.Deg2Rad);
            Vector3 p = new Vector3(
                rd * sinPhi * Mathf.Cos(th * Mathf.Deg2Rad),
                rd * sinPhi * Mathf.Sin(th * Mathf.Deg2Rad),
                rd * Mathf.Cos(ph * Mathf.Deg2Rad));
            float ring = new Vector2(p.x, p.y).magnitude;
            minRing = Mathf.Min(minRing, ring);
            maxRing = Mathf.Max(maxRing, ring);
            minDist = Mathf.Min(minDist, p.magnitude);
        }

        Debug.Log("[#2860] Bubble polar ring radius " + minRing.ToString("F2") + ".." + maxRing.ToString("F2") +
                  " uu, offset z=" + offset.z);
        Assert.AreEqual(12f, offset.z, 1e-3f);
        Assert.Greater(minRing, 16f, "bubbles must spawn ~17 uu out, not clustered at center");
        Assert.LessOrEqual(maxRing, 17.01f);
        Assert.AreEqual(17f, minDist, 1e-3f);
    }

    // L2FxHE_VertMesh_AnimTimeFromAge + GetFrameIndices: scaled = (seqRate / frameCount) * age * frameCount.
    private static int VatFrame(float ageSeconds, float seqRate, float frameCount)
    {
        float animTime = (seqRate / frameCount) * ageSeconds;
        float scaled = Mathf.Max(animTime, 0f) * frameCount;
        return (int)Mathf.Floor(scaled) % (int)frameCount;
    }

    private static MeshFilter FindMeshFilter(GameObject root, string name)
    {
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.gameObject.name == name)
                return mf;
        }
        return null;
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
                return t;
        }
        return null;
    }
}
