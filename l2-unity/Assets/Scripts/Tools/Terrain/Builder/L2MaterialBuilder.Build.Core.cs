#if (UNITY_EDITOR) 
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2MaterialBuilder
{
    [MenuItem("Shnok/2. [Material] Generate staticmesh materials")]
    static void SetupMaterialsMenu() {
        RunSetupMaterials();
    }

    public static void RunSetupMaterials() => RunSetupMaterialsWithOverwrite(false);

    public static void RunSetupMaterialsWithOverwrite(bool overwrite)
    {
        string clearEnv = System.Environment.GetEnvironmentVariable("FINEAGE_MATERIAL_BUILD_CLEAR");
        bool clearAll = clearEnv == "1" || string.Equals(clearEnv, "true", System.StringComparison.OrdinalIgnoreCase);
        if (overwrite && clearAll)
            ClearMaterials();

        ProcessProps(overwrite);
        CreateBaseMaterials(overwrite);
    }
}
#endif