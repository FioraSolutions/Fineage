#if UNITY_EDITOR
using System.Collections.Generic;

public sealed class L2EffectMeshPackageBinding
{
    public List<string> TextureNames = new List<string>();
    public List<string> TextureReferences = new List<string>();
    public int SectionCount;
    public bool TwoSided;
    public bool UseVertexColor;
    public string PrimaryMaterialClass;
    public string PrimaryMaterialPath;
    public bool HasSpecularEnv;
    public string SpecularEnvTextureName;
    public int SpecularEnvMapType = -1;
    public bool HasSelfIllumEnv;
    public string SelfIllumEnvTextureName;
    public int SelfIllumEnvMapType = -1;
    public bool ModulateSpecular2X;
}
#endif
