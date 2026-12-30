#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class L2Shield2844PartBCli
{
    public static void RunCli()
    {
        string repair = L2ShieldSocketBindCatalog.RepairSuspiciousRigSockets();
        string extract = L2ShieldSocketBindCatalog.ExtractAndWrite();
        File.WriteAllText("/tmp/shield-2844-partb-prep.log", repair + "\n" + extract);
        Debug.Log(repair + "\n" + extract);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorApplication.Exit(0);
    }
}
#endif