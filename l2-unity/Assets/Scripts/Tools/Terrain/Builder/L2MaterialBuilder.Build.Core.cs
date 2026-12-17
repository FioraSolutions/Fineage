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
        ProcessProps(overwrite);
        CreateBaseMaterials(overwrite);
    }

    [MenuItem("Shnok/2. [Material] Clear generated materials then build staticmesh")]
    static void SetupMaterialsClearThenBuildMenu()
    {
        ClearMaterials();
        RunSetupMaterialsWithOverwrite(true);
    }
}
#endif