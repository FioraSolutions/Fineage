#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
public static class L2CharCreateHairOverviewCapture {
    static readonly string[] Spotlight = { "MFighter", "FDarkElf", "MDwarf", "FElf", "MOrc" };
    public static void RunCli() {
        string outDir = "/tmp/mac-3012-hair-overviews";
        var a = Environment.GetCommandLineArgs();
        for (int i=0;i<a.Length-1;i++) if (a[i]=="-outDir") outDir=a[i+1];
        Directory.CreateDirectory(outDir);
        foreach (var rn in Spotlight) {
            if (!Enum.TryParse(rn, out CharacterRaceAnimation race)) continue;
            Capture(race, outDir);
        }
        Debug.Log("[CharCreateHairOverview] " + outDir);
    }
    static void Capture(CharacterRaceAnimation race, string outDir) {
        string id=race.ToString(); string gear=CharacterRaceParser.ParseRace(race).ToString();
        string root="Assets/Resources/Data/Animations/"+gear+"/"+id+"/Hair";
        var camGo=new GameObject("cam"); var cam=camGo.AddComponent<Camera>();
        cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(0.15f,0.15f,0.18f);
        cam.fieldOfView=24f;
        try {
            for (int s=0;s<HairGrpCatalog.CharCreateStyleCount(race);s++) {
                if (!HairGrpCatalog.TryGetSlot(race,(byte)s,out var slot)) continue;
                for (int c=0;c<4;c++) foreach (var p in new[]{("ah",slot.HasFront),("bh",slot.HasBack)}) {
                    if (!p.Item2) continue;
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>($"{root}/{id}_h_{s}_{c}_{p.Item1}.prefab");
                    if (!prefab) continue;
                    Snap(prefab,cam,Path.Combine(outDir,$"{id}_s{s}_c{c}_{p.Item1}.png"));
                }
            }
        } finally { UnityEngine.Object.DestroyImmediate(camGo); }
    }
    static void Snap(GameObject prefab, Camera cam, string path) {
        var inst=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.rotation=Quaternion.Euler(0,180,0);
        var b=new Bounds(inst.transform.position,Vector3.one*0.2f);
        foreach (var r in inst.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        float d=Mathf.Max(b.extents.magnitude*2.2f,0.35f);
        cam.transform.position=b.center+new Vector3(0,b.extents.y*0.2f,d);
        cam.transform.LookAt(b.center+Vector3.up*b.extents.y*0.1f);
        var rt=new RenderTexture(256,256,24); cam.targetTexture=rt; cam.Render();
        RenderTexture.active=rt; var tex=new Texture2D(256,256,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,256,256),0,0); tex.Apply();
        File.WriteAllBytes(path,tex.EncodeToPNG());
        RenderTexture.active=null; cam.targetTexture=null; rt.Release();
        UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(inst);
    }
}
#endif
