#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class L2ShieldSocketHoldBatch
{
    const string PlayerAnimRoot = "Assets/Resources/Data/Animations";

    [MenuItem("Fineage/Animation/Align Shield Hold On 1HS Walk+Run")]
    public static void RunMenu()
    {
        string log = Run();
        Debug.Log(log);
        AssetDatabase.SaveAssets();
    }

    public static void RunCli()
    {
        string log = Run();
        File.WriteAllText("/tmp/fineage-shield-hold-align.txt", log);
        Debug.Log(log);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorApplication.Exit(0);
    }

    public static string Run()
    {
        var sb = new StringBuilder();
        string[] families = { "Fighter", "Elf", "DarkElf", "Dwarf", "Orc", "Magic", "Shaman" };
        int changed = 0;
        foreach (string family in families)
        {
            string familyPath = PlayerAnimRoot + "/" + family;
            if (!AssetDatabase.IsValidFolder(familyPath))
                continue;
            foreach (string raceFolder in AssetDatabase.GetSubFolders(familyPath))
            {
                string clips = raceFolder + "/Clips";
                if (!AssetDatabase.IsValidFolder(clips))
                    continue;
                string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { clips });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (clip == null || !L2AnimClipPipeline.IsOneHandShieldLocomotionClipName(clip.name))
                        continue;
                    if (L2AnimClipPipeline.AlignShieldSocketHoldFromSiblingWait(clip))
                    {
                        EditorUtility.SetDirty(clip);
                        changed++;
                        sb.AppendLine("aligned " + path);
                    }
                }
            }
        }

        sb.Insert(0, "L2ShieldSocketHoldBatch changed=" + changed + "\n");
        return sb.ToString();
    }
}
#endif