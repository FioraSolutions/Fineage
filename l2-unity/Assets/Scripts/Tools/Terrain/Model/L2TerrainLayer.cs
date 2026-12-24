#if (UNITY_EDITOR) 
using UnityEngine;
using System;

[System.Serializable]
public class L2TerrainLayer {
    /// <summary>
    /// Index of this layer in the original <c>Layers(N)</c> array of TerrainInfo, not its position
    /// in the parsed list. UE2 declares <c>Layers[32]</c> and the indices are sparse: 22_22 carries
    /// 0..9 plus 31, and unused slots sit in between. Renumbering by list position shifts every
    /// alphamap channel after the first skipped slot and paints the wrong texture on the ground.
    /// </summary>
    public int sourceIndex { get; set; }
    /// <summary>Unreal Texture='Package.Name' reference from TerrainInfo (for bake error messages).</summary>
    public string diffuseTextureRef { get; set; }
    /// <summary>Unreal AlphaMap='Package.Name' reference from TerrainInfo (empty or AlphaMap=None when absent).</summary>
    public string alphaMapTextureRef { get; set; }
    public Texture2D texture { get; set; }
    public Texture2D alphaMap { get; set; }
    public float uScale { get; set; }
    public float vScale { get; set; }
    public float uOffset { get; set; }
    public float vOffset { get; set; }
    public float uPan { get; set; }
    public float vPan { get; set; }
    /// <summary>Official TextureRotation in Unreal rotator units (65536 = 360°).</summary>
    public float textureRotation { get; set; }
    /// <summary>0 = TEXMAPAXIS_XY, 1 = XZ, 2 = YZ.</summary>
    public int textureMapAxis { get; set; }
    public bool useAlpha { get; set; }
    public Vector3 layerScale { get; set; }
}
#endif
