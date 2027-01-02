using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Refs #3057: sword_mesh00 Song/Dance symbol meshes render upright (+90° pitch).</summary>
public sealed class SongSwordMeshOrientation3057EditModeTests
{
    const float UprightPitchUru = 0.25f;
    const string SwordMeshAssetPath =
        "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/sword_mesh00.asset";

    static readonly string[] SongSymbolPrefabPaths =
    {
        "Assets/Resources/Data/Effects/viz_264/ph_song_of_earth_ta/ph_song_of_earth_ta.prefab",
        "Assets/Resources/Data/Effects/viz_265/ph_song_of_life_ta/ph_song_of_life_ta.prefab",
        "Assets/Resources/Data/Effects/viz_267/ph_song_of_warding_ta/ph_song_of_warding_ta.prefab",
        "Assets/Resources/Data/Effects/viz_268/ph_song_of_wind_ta/ph_song_of_wind_ta.prefab",
        "Assets/Resources/Data/Effects/viz_269/ph_song_of_hunter_ta/ph_song_of_hunter_ta.prefab",
        "Assets/Resources/Data/Effects/viz_270/ph_song_of_invocation_ta/ph_song_of_invocation_ta.prefab",
    };

    [Test]
    public void Sword_mesh_blade_long_axis_is_local_Z()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(SwordMeshAssetPath);
        Assert.IsNotNull(mesh);
        Vector3 extent = mesh.bounds.extents;
        Assert.Greater(extent.z, extent.y * 5f,
            "sword_mesh00 blade span must dominate on local Z for pitch-upright remap");
    }

    [Test]
    public void Song_symbol_emitters_use_fixed_upright_start_spin_pitch()
    {
        Mesh swordMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SwordMeshAssetPath);
        Assert.IsNotNull(swordMesh);

        foreach (string prefabPath in SongSymbolPrefabPaths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, prefabPath);
            MeshRenderer[] renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            bool foundSword = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshFilter filter = renderers[i].GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh != swordMesh)
                {
                    continue;
                }

                foundSword = true;
                Material mat = renderers[i].sharedMaterial;
                Assert.IsNotNull(mat, prefabPath + " sword renderer material");
                Vector4 pitch = mat.GetVector("_StartSpinPitchRangeUc");
                Assert.AreEqual(UprightPitchUru, pitch.x, 1e-4f, prefabPath + " pitch min");
                Assert.AreEqual(UprightPitchUru, pitch.y, 1e-4f, prefabPath + " pitch max");
            }

            Assert.IsTrue(foundSword, prefabPath + " must contain sword_mesh00 symbol emitter");
        }
    }

    [Test]
    public void Generator_override_maps_sword_mesh_to_upright_pitch()
    {
        var emitter = new UcEmitterDefinition
        {
            StaticMeshReference = "StaticMesh'LineageEffectsStaticmeshes.Elf.sword_mesh00'",
            StartSpinRange = new UcVectorRange(
                new UcRange(0f, 0f),
                new UcRange(0f, 0f),
                new UcRange(0f, 0f)),
        };

        Assert.IsTrue(L2EffectGeneratorAssetOverrides.TryGetElfSwordMeshUprightSpinRemap(
            emitter,
            out _,
            out UcRange pitch,
            out _));
        Assert.AreEqual(UprightPitchUru, pitch.Min, 1e-4f);
        Assert.AreEqual(UprightPitchUru, pitch.Max, 1e-4f);
    }
}