using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2357: every official world emitter definition (Data/Effects/world/we_*/we_*.uc) has a generated prefab that
/// OfficialWorldEmitterPlayback can load through Resources and play (L2Particle root with particle renderers).
/// Disabled streams (Disabled=True) and unbound MeshEmitters (StaticMesh=None, the "Dumy" streams UE2's
/// UMeshEmitter never renders) are not baked; every other MeshEmitter needs its real mesh, no Quad substitute.
/// </summary>
public sealed class WorldEmitterPrefabCoverage2357EditModeTests
{
    const string WorldAssets = "Assets/Resources/Data/Effects/world";

    static IEnumerable<string> WorldClasses()
    {
        string full = Path.Combine(Directory.GetCurrentDirectory(), WorldAssets);
        foreach (string dir in Directory.GetDirectories(full, "we_*"))
        {
            string cls = Path.GetFileName(dir);
            if (File.Exists(Path.Combine(dir, cls + ".uc")))
                yield return cls;
        }
    }

    // A stream renders in UE2 unless it is Disabled=True, or it is a MeshEmitter with StaticMesh=None.
    static bool HasLiveStream(string cls)
    {
        string uc = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), WorldAssets, cls, cls + ".uc"));
        foreach (Match m in Regex.Matches(uc, @"Begin Object Class=(\w+) Name=\w+(.*?)End Object", RegexOptions.Singleline))
        {
            string body = m.Groups[2].Value;
            if (Regex.IsMatch(body, @"^\s*Disabled=True\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                continue;
            if (m.Groups[1].Value == "MeshEmitter" && !body.Contains("StaticMesh=StaticMesh'"))
                continue;
            return true;
        }
        return false;
    }

    [Test]
    public void Every_world_emitter_uc_has_a_playable_prefab()
    {
        var missing = new List<string>();
        int total = 0;
        foreach (string cls in WorldClasses())
        {
            total++;
            GameObject prefab = Resources.Load<GameObject>("Data/Effects/world/" + cls + "/" + cls);
            if (prefab == null) { missing.Add(cls + " (no prefab)"); continue; }
            if (prefab.GetComponent<L2Particle>() == null) { missing.Add(cls + " (no L2Particle)"); continue; }
            bool live = HasLiveStream(cls);
            int renderers = prefab.GetComponentsInChildren<Renderer>(true).Length;
            if (live && renderers == 0)
                missing.Add(cls + " (no renderers)");
            else if (!live && renderers > 0)
                missing.Add(cls + " (every stream is Disabled=True in the original, yet renderers were baked)");
        }
        Assert.Greater(total, 900, "world emitter .uc set unexpectedly small");
        Assert.IsEmpty(missing, missing.Count + "/" + total + " world emitters not playable: " +
            string.Join(", ", missing.GetRange(0, Mathf.Min(20, missing.Count))));
    }

    [Test]
    public void Dumy_mesh_emitter_without_static_mesh_is_not_baked_and_live_streams_are()
    {
        const string cls = "we_6fd0db90fcad1fc2"; // MeshEmitter_0 "Dumy" StaticMesh=None; SpriteEmitter_1/_4 Disabled
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldAssets + "/" + cls + "/" + cls + ".prefab");
        Assert.IsNotNull(prefab, cls + " prefab missing");
        Assert.IsNull(prefab.transform.Find("MeshEmitter_0"), "unbound MeshEmitter must not be baked (no Quad)");
        Assert.IsNull(prefab.transform.Find("SpriteEmitter_1"), "Disabled=True stream must not be baked");
        Assert.IsNull(prefab.transform.Find("SpriteEmitter_4"), "Disabled=True stream must not be baked");
        Assert.IsNotNull(prefab.transform.Find("SpriteEmitter_2"), "live stream SpriteEmitter_2 missing");
        Assert.IsNotNull(prefab.transform.Find("SpriteEmitter_3"), "live stream SpriteEmitter_3 missing");
    }
}
