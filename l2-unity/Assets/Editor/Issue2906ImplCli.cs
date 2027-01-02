#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Issue #2906 — GPU strip capture (sim clock, compositor + GpuDrawQueue flush).</summary>
public static class Issue2906ImplCli
{
    internal const string OutDir = "/Users/nikitarakitin/fineage-review-export/2906-impl";
    internal const string ProbePath = "/tmp/fineage-2906-impl-probe.txt";
    const int ShotW = 640;
    const int ShotH = 480;
    const uint SleepMask = 0x00000080u;

    public static void RunCliVerifyMoonAt2p5And3()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder(8_000);
        sb.AppendLine("#2906 verify moon visible at 2.5s and 3.0s (sim clock)");
        try
        {
            EnsureL2FxCompositorEnabled();
            RunSimTo(2.5f, out int active25);
            RunSimTo(3f, out int active30);
            sb.AppendLine("t=2.5 activeParticles=" + active25);
            sb.AppendLine("t=3.0 activeParticles=" + active30);
            sb.AppendLine("moon_visible_2p5=" + (active25 >= 1));
            sb.AppendLine("moon_visible_3p0=" + (active30 >= 1));
            File.WriteAllText(ProbePath, sb.ToString());
            Debug.Log("[Issue2906Impl] verify OK " + ProbePath);
            EditorApplication.Exit(active25 >= 1 && active30 >= 1 ? 0 : 1);
        }
        catch (Exception ex)
        {
            sb.AppendLine("FATAL: " + ex);
            File.WriteAllText(ProbePath, sb.ToString());
            Debug.LogError(ex);
            EditorApplication.Exit(1);
        }
    }

    public static void RunCliGpuStripAfter()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder(32_000);
        sb.AppendLine("#2906 GPU strip after-fix 2.0s..6.0s step 0.2s");
        try
        {
            EnsureL2FxCompositorEnabled();
            CaptureStrip("after", sb);
            File.WriteAllText(Path.Combine(OutDir, "strip-after-log.txt"), sb.ToString());
            Debug.Log("[Issue2906Impl] strip OK " + OutDir);
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            sb.AppendLine("FATAL: " + ex);
            File.WriteAllText(ProbePath, sb.ToString());
            Debug.LogError(ex);
            EditorApplication.Exit(1);
        }
    }

    static void CaptureStrip(string label, StringBuilder sb)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        L2FxGpuDrawQueue.Clear();

        var lightGo = new GameObject("MeasureLight");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        lightGo.AddComponent<UniversalAdditionalLightData>();

        Camera cam = CreateCamera();
        GameObject gremlin = SpawnSleepPawn();
        Entity entity = gremlin.GetComponent<Entity>();
        EntityAbnormalVisuals visuals = gremlin.GetComponent<EntityAbnormalVisuals>();
        visuals.SyncNow();
        AssertSleepFx(visuals, out GameObject sleepFx);
        ParticleGroupV2[] groups = sleepFx.GetComponentsInChildren<ParticleGroupV2>(true);
        ConfigureCamera(cam, sleepFx.transform.position + Vector3.up * 0.05f);

        const float dt = 1f / 30f;
        const float playAt = 10_000f;
        float t = 0f;
        while (t <= 6.01f)
        {
            float now = playAt + t;
            visuals.Tick(dt);
            for (int g = 0; g < groups.Length; g++)
            {
                groups[g].TickAt(now);
                InvokeLateDraw(groups[g]);
            }

            if (t + 1e-4f >= 2f)
            {
                float shotT = Mathf.Round(t * 5f) / 5f;
                if (Mathf.Abs(t - shotT) < dt * 0.51f)
                {
                    string name = label + "-t" + shotT.ToString("F1", CultureInfo.InvariantCulture).Replace('.', 'p') + "s.png";
                    string path = Path.Combine(OutDir, name);
                    CapturePngGpu(cam, path);
                    long bytes = new FileInfo(path).Length;
                    sb.AppendLine("t=" + shotT.ToString("F1", CultureInfo.InvariantCulture) +
                                  " path=" + path + " bytes=" + bytes +
                                  " active=" + groups[0].ActiveParticleCount +
                                  " blank=" + (bytes < 10_000));
                }
            }

            t += dt;
        }

        UnityEngine.Object.DestroyImmediate(sleepFx);
        UnityEngine.Object.DestroyImmediate(cam.gameObject);
        UnityEngine.Object.DestroyImmediate(lightGo);
        UnityEngine.Object.DestroyImmediate(gremlin);
    }

    static void RunSimTo(float endT, out int active)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject gremlin = SpawnSleepPawn();
        Entity entity = gremlin.GetComponent<Entity>();
        EntityAbnormalVisuals visuals = gremlin.GetComponent<EntityAbnormalVisuals>();
        visuals.SyncNow();
        AssertSleepFx(visuals, out GameObject sleepFx);
        ParticleGroupV2 group = sleepFx.GetComponentInChildren<ParticleGroupV2>(true);

        const float dt = 1f / 30f;
        const float playAt = 20_000f;
        float t = 0f;
        active = 0;
        while (t <= endT + 1e-4f)
        {
            float now = playAt + t;
            visuals.Tick(dt);
            group.TickAt(now);
            InvokeLateDraw(group);
            t += dt;
        }

        active = group.ActiveParticleCount;
        UnityEngine.Object.DestroyImmediate(gremlin);
    }

    static void AssertSleepFx(EntityAbnormalVisuals visuals, out GameObject sleepFx)
    {
        if (visuals == null || !visuals.TryGetActiveFx(AbnormalAveFlags.Sleep, out sleepFx) || sleepFx == null)
            throw new InvalidOperationException("Sleep FX not active");
    }

    static GameObject SpawnSleepPawn()
    {
        var pawn = new GameObject("SleepPawn_Impl");
        pawn.AddComponent<Entity>();
        var head = new GameObject("Bip01 head");
        head.transform.SetParent(pawn.transform, false);
        pawn.GetComponent<Entity>().SetAbnormalEffectMask(SleepMask);
        return pawn;
    }

    static Camera CreateCamera()
    {
        var camGo = new GameObject("MeasureCamera");
        var cam = camGo.AddComponent<Camera>();
        camGo.AddComponent<UniversalAdditionalCameraData>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.cullingMask = L2FxCompositorLayers.EnsureCullingMaskIncludesSkillEffect(~0);
        return cam;
    }

    static void ConfigureCamera(Camera cam, Vector3 lookAt)
    {
        Vector3 eye = lookAt + new Vector3(-1.2f, 0.15f, -1.8f);
        cam.transform.position = eye;
        cam.transform.LookAt(lookAt);
    }

    static void CapturePngGpu(Camera cam, string path)
    {
        L2FxCompositorRuntime.SetPreferGpuQueue(true);
        var rt = new RenderTexture(ShotW, ShotH, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevRt = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        L2FxGpuDrawQueue.FlushImmediateFallback();
        cam.Render();
        var tex = new Texture2D(ShotW, ShotH, TextureFormat.RGBA32, false);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, ShotW, ShotH), 0, 0);
        tex.Apply();
        cam.targetTexture = prevRt;
        RenderTexture.active = prevActive;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        L2FxCompositorRuntime.SetPreferGpuQueue(false);
    }

    static void InvokeLateDraw(ParticleGroupV2 group)
    {
        FieldInfo rtField = typeof(ParticleGroupV2).GetField("_runtime", BindingFlags.Instance | BindingFlags.NonPublic);
        object runtime = rtField?.GetValue(group);
        MethodInfo late = runtime?.GetType().GetMethod("LateDraw", BindingFlags.Instance | BindingFlags.Public);
        late?.Invoke(runtime, null);
    }

    static void EnsureL2FxCompositorEnabled()
    {
        const string rendererPath = "Assets/Rendering/URP/URP_Renderer.asset";
        var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
        if (renderer == null)
            return;
        foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
        {
            if (feature != null && feature.name == "L2FxCompositorRendererFeature" && !feature.isActive)
            {
                feature.SetActive(true);
                EditorUtility.SetDirty(renderer);
            }
        }
    }
}
#endif