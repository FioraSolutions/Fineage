#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Captures wait_1HS + dark crystal shield per playable body for #2844 Part B.</summary>
public static class L2Shield2844ScreenshotCli
{
    const string DarkCrystal = "dark_crystal_shield_m00_sh";
    const float Step2Tolerance = 0.06f;
    const string OutDir = "/tmp/mac-2844-partb-screens";

    static readonly (string family, string race)[] Bodies =
    {
        ("Fighter", "MFighter"), ("Fighter", "FFighter"),
        ("Elf", "MElf"), ("Elf", "FElf"),
        ("DarkElf", "MDarkElf"), ("DarkElf", "FDarkElf"),
        ("Dwarf", "MDwarf"), ("Dwarf", "FDwarf"),
        ("Orc", "MOrc"), ("Orc", "FOrc"), ("Orc", "MShaman"), ("Orc", "FShaman"),
        ("Magic", "MMagic"), ("Magic", "FMagic"),
    };

    public static void RunCli()
    {
        Directory.CreateDirectory(OutDir);
        var lines = new List<string> { "# Shield 2844 Part B screenshots", "" };
        foreach (var (_, race) in Bodies)
        {
            bool pass = TryCapture(race, out string note);
            lines.Add($"- **{race}**: {(pass ? "PASS" : "FAIL")} — {note}");
        }

        File.WriteAllText("/tmp/mac-result-2844-partb-screens.md", string.Join("\n", lines));
        Debug.Log(string.Join("\n", lines));
        EditorApplication.Exit(0);
    }

    static bool TryCapture(string race, out string note)
    {
        note = "";
        if (!Enum.TryParse(race, out CharacterRaceAnimation raceEnum))
        {
            note = "bad race id";
            return false;
        }

        string[] guids = AssetDatabase.FindAssets(race + "_anim t:Prefab", new[] { "Assets/Resources/Data/Animations" });
        GameObject prefab = null;
        string folder = null;
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!Path.GetFileNameWithoutExtension(p).StartsWith(race + "_anim", StringComparison.OrdinalIgnoreCase))
                continue;
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            folder = Path.GetDirectoryName(p);
            if (prefab != null)
                break;
        }

        if (prefab == null)
        {
            note = "no rig prefab";
            return false;
        }

        var rig = UnityEngine.Object.Instantiate(prefab);
        rig.transform.position = Vector3.zero;
        rig.transform.rotation = Quaternion.identity;
        AnimationClip wait = FindWait1HsClip(race);
        if (wait != null)
            wait.SampleAnimation(rig, 0f);

        Transform sock = Find(rig.transform, "Shield_L_Bone");
        if (sock == null)
        {
            UnityEngine.Object.DestroyImmediate(rig);
            note = "Shield_L_Bone missing";
            return false;
        }

        var wpn = Resources.Load<GameObject>("Data/Animations/LineageWeapons/" + DarkCrystal);
        if (wpn == null)
        {
            UnityEngine.Object.DestroyImmediate(rig);
            note = "shield prefab missing";
            return false;
        }

        var mount = WeaponAttachProfileResolver.Resolve(
            new Weapongrp { Model = "LineageWeapons." + DarkCrystal, WeaponType = WeaponType.shield },
            WeaponAttachEquipMode.Shield).Mounts[0];
        var shield = UnityEngine.Object.Instantiate(wpn);
        WeaponAttachApplicator.Apply(shield, sock, mount, 1f, raceEnum);

        Vector3 fwd = rig.transform.forward;
        fwd.y = 0f;
        fwd.Normalize();
        Vector3 n = shield.transform.TransformDirection(Vector3.up);
        var flat = new Vector3(n.x, 0f, n.z).normalized;
        float dot = Vector3.Dot(flat, fwd);

        var camGo = new GameObject("cam");
        var cam = camGo.AddComponent<Camera>();
        cam.transform.position = rig.transform.position + new Vector3(0f, 1.4f, -2.5f);
        cam.transform.LookAt(sock.position + Vector3.up * 0.3f);
        cam.backgroundColor = Color.gray;
        cam.clearFlags = CameraClearFlags.SolidColor;

        var rt = new RenderTexture(640, 480, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(640, 480, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0);
        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        string path = Path.Combine(OutDir, race + "_wait1hs_shield.png");
        File.WriteAllBytes(path, png);

        UnityEngine.Object.DestroyImmediate(tex);
        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(shield);
        UnityEngine.Object.DestroyImmediate(rig);

        float expected;
        bool haveExpected = TryExpectedDot(race, out expected);
        float tol = haveExpected ? Step2Tolerance : 0.75f;
        note = $"dot={dot:F3}" + (haveExpected ? $" expected={expected:F3}±{tol}" : "") + $" → {path}";
        return haveExpected ? Mathf.Abs(dot - expected) <= tol : dot >= tol;
    }

    static bool TryExpectedDot(string race, out float dot)
    {
        dot = 0f;
        string fixture = "Assets/Tests/EditMode/Fixtures/shield-grip-wait1hs-forward-dots-step2.json";
        foreach (string line in File.ReadAllLines(fixture))
        {
            string t = line.Trim();
            if (!t.StartsWith("\"" + race + "\""))
                continue;
            string num = t.Substring(t.IndexOf(':') + 1).Trim().TrimEnd(',');
            return float.TryParse(num, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out dot);
        }

        return false;
    }

    static AnimationClip FindWait1HsClip(string race)
    {
        foreach (string g in AssetDatabase.FindAssets("t:AnimationClip " + race, new[] { "Assets/Resources/Data/Animations" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.IndexOf("/LineageNPCs/", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            string fn = Path.GetFileNameWithoutExtension(p);
            if (fn.StartsWith("e_", StringComparison.OrdinalIgnoreCase))
                continue;
            if (fn.IndexOf("_" + race, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            string lower = fn.ToLowerInvariant();
            if (lower.Contains("atkwait") || !lower.Contains("wait_1hs"))
                continue;
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(p))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                    return c;
        }

        return null;
    }

    static Transform Find(Transform root, string name)
    {
        if (root.name == name)
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = Find(root.GetChild(i), name);
            if (c != null)
                return c;
        }

        return null;
    }
}
#endif