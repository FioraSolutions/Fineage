#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using System;

public partial class L2BrushBuilder
{
    static Material FindMaterial(string texture) {
        string path = TextureUtils.GetMaterialPath(texture);
        Material m = path != null ? AssetDatabase.LoadAssetAtPath<Material>(path) : null;
        if (m != null) return m;
        string[] parts = texture.Split('.');
        string pkg = parts[0], file = parts[parts.Length - 1];
        string best = null;
        foreach (var g in AssetDatabase.FindAssets(file + " t:Material", new[] { "Assets/Resources/Data/Textures" })) {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!string.Equals(Path.GetFileNameWithoutExtension(p), file, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (p.IndexOf("/" + pkg + "/", System.StringComparison.OrdinalIgnoreCase) >= 0) { best = p; break; }
            if (best == null) best = p;
        }
        if (best != null) return AssetDatabase.LoadAssetAtPath<Material>(best);
        // Shader-object reference (Oren_DEV_T.Iron_net_1): the BSP names a UE2 Shader,
        // not a Texture. Resolve its props chain to the diffuse texture and bake the
        // material from that, through the same evaluator the runtime uses.
        Material chainMat = CreateMaterialFromShaderChain(texture, pkg);
        if (chainMat != null) return chainMat;
        // texture exported but no material yet -> make a URP Lit one next to it
        foreach (var g in AssetDatabase.FindAssets(file + " t:Texture2D", new[] { "Assets/Resources/Data/Textures" })) {
            string tp = AssetDatabase.GUIDToAssetPath(g);
            if (!string.Equals(Path.GetFileNameWithoutExtension(tp), file, System.StringComparison.OrdinalIgnoreCase)) continue;
            string dir = Path.GetDirectoryName(tp).Replace('\\', '/') + "/Materials";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(tp).Replace('\\', '/'), "Materials");
            var nm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            nm.SetTexture("_BaseMap", t); nm.SetTexture("_MainTex", t); nm.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(nm, dir + "/" + file + ".mat");
            return nm;
        }
        // No material, no Shader chain, no texture: a silent gray placeholder would
        // ship as solid geometry with the wrong look. Fail naming the reference.
        throw new InvalidDataException("[Brushes] BSP texture '" + texture + "' has no material, "
            + "no UE2 Shader props chain, and no imported texture under Assets/Resources/Data/Textures; "
            + "extract it from the retail package and rebake");
    }

    /// <summary>
    /// Builds the material for a BSP Shader-object reference from its committed props
    /// chain. Package-scoped: only props from the reference's own package resolve;
    /// a same-named shader in another package is a different asset. Null when the
    /// reference has no props in its package (caller falls through to textures).
    /// </summary>
    static Material CreateMaterialFromShaderChain(string texture, string pkg) {
        string shortName = L2Ue2MaterialChain.ShortName(texture);
        if (string.IsNullOrEmpty(shortName)) return null;
        // Package-scoped props: resolve against the reference package only.
        string package = L2Ue2MaterialChain.PackageName(texture) ?? pkg;
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> pair in L2TwoSidedMaterials.Props)
            props[pair.Key] = pair.Value;
        if (L2TwoSidedMaterials.TryGetPackageProps(package, shortName, out string scoped))
            props[shortName] = scoped;
        if (!props.ContainsKey(shortName)) return null;

        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(shortName, props);
        if (eval.Errors.Count > 0)
            throw new InvalidDataException("[Brushes] BSP shader '" + texture + "' props evaluation failed: "
                + string.Join("; ", eval.Errors));
        if (string.IsNullOrEmpty(eval.DiffuseTexture))
            throw new InvalidDataException("[Brushes] BSP shader '" + texture + "' has no diffuse texture in its props chain");

        string diffusePath = ResolveChainTexturePath(eval.DiffuseTexture, texture);
        var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
        if (diffuse == null)
            throw new InvalidDataException("[Brushes] BSP shader '" + texture + "' diffuse '"
                + eval.DiffuseTexture + "' texture missing at " + diffusePath);

        // Material lives next to the diffuse texture, named after the BSP reference
        // (Iron_net_1.mat beside Iron_net.png), so GetMaterialPath finds it next bake.
        string texDir = Path.GetDirectoryName(diffusePath).Replace('\\', '/');
        string matDir = texDir + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir))
            AssetDatabase.CreateFolder(texDir, "Materials");
        string matPath = matDir + "/" + shortName + ".mat";
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = shortName };
        AssetDatabase.CreateAsset(mat, matPath);
        // Same Apply the runtime drives (alpha test, cull, queue from the eval).
        L2Ue2MaterialApply.Apply(mat, eval, 0f, reference =>
            string.Equals(reference, eval.DiffuseTexture, StringComparison.OrdinalIgnoreCase)
                ? (Texture)diffuse
                : AssetDatabase.LoadAssetAtPath<Texture2D>(ResolveChainTexturePath(reference, texture)));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Index path for a chain texture reference; throws naming the reference when absent or ambiguous.</summary>
    static string ResolveChainTexturePath(string reference, string forMaterial) {
        // streamingAssetsPath is <project>/Assets/StreamingAssets — the index lives
        // there (same root L2TwoSidedMaterials reads); dataPath/../ would miss Assets/.
        string indexPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Materials/ue2-texture-index.tsv");
        var names = new List<string>();
        var packages = new List<string>();
        var paths = new List<string>();
        L2Ue2MaterialApply.LoadIndex(Path.GetFullPath(indexPath), names, packages, paths);
        var errors = new List<string>();
        string picked = L2Ue2MaterialApply.PickTexturePath(names, packages, paths, reference, errors, forMaterial);
        if (picked == null)
            throw new InvalidDataException("[Brushes] chain texture '" + reference + "' for '" + forMaterial
                + "' not resolved: " + (errors.Count > 0 ? string.Join("; ", errors) : "no index entry"));
        // Index paths carry no extension; LoadAssetAtPath needs the real file. The
        // asset must exist on disk under the index prefix with a texture extension.
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        foreach (string ext in new[] { ".png", ".tga", ".jpg", ".jpeg", ".bmp", ".psd", ".exr", ".hdr", ".tif", ".tiff" }) {
            string candidate = picked + ext;
            if (File.Exists(Path.Combine(projectRoot, "Assets/Resources", candidate.Replace('/', Path.DirectorySeparatorChar))))
                return "Assets/Resources/" + candidate;
        }
        throw new InvalidDataException("[Brushes] chain texture '" + reference + "' for '" + forMaterial
            + "' resolved to index path '" + picked + "' but no texture file exists under Assets/Resources/"
            + picked + " with a known texture extension (.png/.tga/.jpg/...)");
    }

    static GameObject Build(Brush[] brushes) {
        GameObject brushContainer = new GameObject("Brushes");

        foreach(Brush b in brushes) {
            if(b.position == Vector3.zero) {
                // Debug.LogWarning(b.name + " position is null");
                continue;
            }
            if(b.polyFlags != null) {
                List<string> polyFlags = new List<string>(b.polyFlags);
                if (polyFlags.Contains("PF_Invisible")) {
                    continue;
                }
                if (polyFlags.Contains("PF_NotSolid")) {
                    continue;
                }
            }

            GameObject brush = new GameObject(b.name);
            brush.transform.parent = brushContainer.transform;
            brush.transform.position = VectorUtils.ConvertPosToUnity(b.position) - VectorUtils.ConvertPosToUnity(b.prePivot);

            // Debug.Log(b.name);
            Model model = b.model;
            Poly poly = model.poly;

            for(int i = 0; i < poly.polyData.Length; i++) {
                PolyData polyData = poly.polyData[i];

                // Adjust verticles
                for(int p = 0; p < polyData.vertices.Length; p++) {
                    polyData.vertices[p] = VectorUtils.ConvertPosToUnity(polyData.vertices[p]);
                }

                List<string> pPolyFlags = new List<string>(polyData.polyFlags);

                // FakeBackdrop is the UE2 environment pass, not a textured
                // solid wall. It is drawn separately from the BSP geometry.
                if(pPolyFlags.Contains("PF_Invisible") || pPolyFlags.Contains("PF_NotSolid")
                    || pPolyFlags.Contains("PF_FakeBackdrop")) {
                    continue;
                }
                
                if(b.csgOper == "CSG_Subtract") {
                    // Only draw bottom face
                    // if (i != poly.polyData.Length - 1) {
                    //continue;
                    //}
                }

                //GameObject mesh = createMesh(b.csgOper, polyData);

                GameObject mesh = createProbuilderMesh(b.csgOper, polyData, i);
                mesh.transform.parent = brush.transform;
                mesh.transform.localPosition = Vector3.zero;
            }
        }

        return brushContainer;
    }
}
#endif
