#if (UNITY_EDITOR) 
using System;

public enum GenerationMode {
    Load,
    Generate
}

[System.Serializable]
public class MapGenerationData {
    public string mapName;
    public bool enabled = true;
    public GenerationMode generationMode = GenerationMode.Generate;
    public bool generateHeightmaps = true;
    public bool generateUVLayers = true;
    public bool generateDecoLayers = true;
    public bool generateStaticMeshes = true;
    public bool generateBrushes = true;
    /// <summary>Required when <see cref="generateStaticMeshes"/> is true.</summary>
    public float meshLocalYawFixDegrees;
    public bool meshLocalYawFixSpecified;
}
#endif
