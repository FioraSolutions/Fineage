using System.Text;
using UnityEngine;

/// <summary>
/// Batch 43 / #2907: one-shot boot log for runtime shader resolution (Shader.Find, Resources, isSupported).
/// </summary>
public static class L2RuntimeShaderProbe2907
{
    public const string LogPrefix = "[L2ShaderProbe2907]";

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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void BootProbe()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LogAll();
#endif
    }

    /// <summary>Logs one line per shader; safe to call from Editor batchmode CLI.</summary>
    public static void LogAll()
    {
        var summary = new StringBuilder();
        summary.Append(LogPrefix).Append(" begin count=").Append(Entries.Length);
        Debug.Log(summary.ToString());

        for (int i = 0; i < Entries.Length; i++)
        {
            Entry entry = Entries[i];
            Shader findShader = Shader.Find(entry.ShaderName);
            Shader resourcesShader = Resources.Load<Shader>(entry.ResourcesPath);
            Shader probeShader = findShader != null ? findShader : resourcesShader;

            bool findOk = findShader != null;
            bool resourcesOk = resourcesShader != null;
            bool supported = probeShader != null && probeShader.isSupported;

            Debug.Log(
                LogPrefix
                + " #"
                + (i + 1)
                + "/"
                + Entries.Length
                + " name="
                + entry.ShaderName
                + " find="
                + findOk
                + " resources="
                + resourcesOk
                + " supported="
                + supported);
        }

        Debug.Log(LogPrefix + " end");
    }
}