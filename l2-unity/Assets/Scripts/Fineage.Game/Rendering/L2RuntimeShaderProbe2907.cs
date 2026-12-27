using System;
using UnityEngine;

/// <summary>
/// Batch 43 / #2907: optional boot log for runtime shader resolution (Shader.Find, Resources, isSupported).
/// Enabled in players with <c>-l2ShaderProbe</c> (release and dev); Editor CLI/menu always runs via <see cref="LogAll"/>.
/// </summary>
public static class L2RuntimeShaderProbe2907
{
    public const string LogPrefix = "[L2ShaderProbe2907]";
    public const string ProbeArg = "-l2ShaderProbe";

    readonly struct Entry
    {
        public readonly string ShaderName;
        public readonly string ResourcesPath;

        public Entry(string shaderName, string resourcesPath)
        {
            ShaderName = shaderName;
            ResourcesPath = resourcesPath;
        }
    }

    /// <summary>Issue #2907 world/sky/post/compositor set (22 shaders).</summary>
    static readonly Entry[] Entries =
    {
        new("L2/Sky/StarField", "Data/Shaders/Sky/L2StarField"),
        new("L2/Sky/Cloud", "Data/Shaders/Sky/L2Cloud"),
        new("L2/Sky/CloudMyst", "Data/Shaders/Sky/L2CloudMyst"),
        new("L2/Sky/HazeRing", "Data/Shaders/Sky/L2HazeRing"),
        new("L2/Sky/CelestialDisc", "Data/Shaders/Sky/L2CelestialDisc"),
        new("L2/Sky/BackdropUnlit", "Data/Shaders/World/L2SkyBackdropUnlit"),
        new("Hidden/L2/SkyBackdrop", "Data/Shaders/Sky/L2SkyBackdrop"),
        new("L2/World/WaterModulate2X", "Data/Shaders/World/L2WaterModulate2X"),
        new("L2/World/TerrainBaseModulate2X", "Data/Shaders/World/L2TerrainSplatModulate2X"),
        new("L2/World/TerrainLayerModulate2X", "Data/Shaders/World/L2TerrainLayerModulate2X"),
        new("L2/World/Ue2Chain", "Data/Shaders/World/L2Ue2Chain"),
        new("L2/World/StaticMeshModulate2X", "Data/Shaders/World/L2StaticMeshModulate2X"),
        new("L2/World/TreeLeafModulate2X", "Data/Shaders/World/L2TreeLeafModulate2X"),
        new("L2/World/TreeModulate2X", "Data/Shaders/World/L2TreeModulate2X"),
        new("L2/World/FlameAdd", "Data/Shaders/World/L2FlameAdd"),
        new("Hidden/L2/FxColorTransfer", "Data/Shaders/Skills/Common/Decompile_Common/L2FxColorTransfer"),
        new("Hidden/L2/FxPostBloomContrast", "Data/Shaders/Skills/Common/Decompile_Common/L2FxPostBloomContrast"),
        new("Hidden/L2/YebisPost", "Data/Shaders/Post/L2YebisPost"),
        new("L2/Items/DropMeshMasked", "Data/Shaders/Items/L2DropMeshMasked"),
        new("L2/Effects/EnchantAura", "Data/Shaders/Effects/EnchantAura"),
        new("L2/UI/BitmapFontScreenSpace", "Data/Shaders/UI/L2BitmapFontScreenSpace"),
        new("Shader Graphs/L2Grass", "Data/Shaders/L2Grass"),
    };

    static Shader[] _beforeSceneFind;
    static Shader[] _afterSceneFind;

    static bool ProbeRequested()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == ProbeArg)
                return true;
        }

        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void BootProbeBeforeSceneLoad()
    {
        if (!ProbeRequested())
            return;

        _beforeSceneFind = new Shader[Entries.Length];
        LogShaderFindPass("BeforeSceneLoad", _beforeSceneFind);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootProbeAfterSceneLoad()
    {
        if (!ProbeRequested())
            return;

        _afterSceneFind = new Shader[Entries.Length];
        LogShaderFindPass("AfterSceneLoad", _afterSceneFind);
        LogResourcesPass();
        Debug.Log(LogPrefix + " end");
    }

    /// <summary>Runs all passes in order; Editor batchmode CLI and menu.</summary>
    public static void LogAll()
    {
        _beforeSceneFind = new Shader[Entries.Length];
        LogShaderFindPass("BeforeSceneLoad", _beforeSceneFind);

        _afterSceneFind = new Shader[Entries.Length];
        LogShaderFindPass("AfterSceneLoad", _afterSceneFind);

        LogResourcesPass();
        Debug.Log(LogPrefix + " end");
    }

    static void LogShaderFindPass(string loadPhase, Shader[] store)
    {
        Debug.Log(LogPrefix + " pass=" + loadPhase + " method=Shader.Find begin count=" + Entries.Length);

        for (int i = 0; i < Entries.Length; i++)
        {
            Entry entry = Entries[i];
            Shader shader = Shader.Find(entry.ShaderName);
            store[i] = shader;

            string line =
                LogPrefix
                + " pass="
                + loadPhase
                + " #"
                + (i + 1)
                + "/"
                + Entries.Length
                + " lookupName="
                + entry.ShaderName
                + " shaderName="
                + ShaderObjectName(shader)
                + " isSupported="
                + ShaderIsSupported(shader);

            if (loadPhase == "AfterSceneLoad" && _beforeSceneFind != null)
                line += " refEqualsBeforeSceneFind=" + ReferenceEquals(shader, _beforeSceneFind[i]);

            Debug.Log(line);
        }

        Debug.Log(LogPrefix + " pass=" + loadPhase + " method=Shader.Find end");
    }

    static void LogResourcesPass()
    {
        Debug.Log(LogPrefix + " pass=AfterSceneLoad method=Resources.Load begin count=" + Entries.Length);

        for (int i = 0; i < Entries.Length; i++)
        {
            Entry entry = Entries[i];
            Shader resourcesShader = Resources.Load<Shader>(entry.ResourcesPath);
            Shader afterFind = _afterSceneFind != null ? _afterSceneFind[i] : null;

            Debug.Log(
                LogPrefix
                + " pass=ResourcesLoad #"
                + (i + 1)
                + "/"
                + Entries.Length
                + " lookupName="
                + entry.ShaderName
                + " resourcesPath="
                + entry.ResourcesPath
                + " shaderName="
                + ShaderObjectName(resourcesShader)
                + " isSupported="
                + ShaderIsSupported(resourcesShader)
                + " refEqualsAfterSceneFind="
                + ReferenceEquals(resourcesShader, afterFind));
        }

        Debug.Log(LogPrefix + " pass=AfterSceneLoad method=Resources.Load end");
    }

    static string ShaderObjectName(Shader shader) => shader != null ? shader.name : "<null>";

    static bool ShaderIsSupported(Shader shader) => shader != null && shader.isSupported;
}