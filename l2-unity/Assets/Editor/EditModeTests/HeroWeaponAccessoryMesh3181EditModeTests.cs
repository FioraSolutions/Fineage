using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3181 PR1: hero accessory wing mesh env-map shading (fx_m_t0147 / GoldCubeFX).
/// </summary>
public sealed class HeroWeaponAccessoryMesh3181EditModeTests
{
    const string EffectsRoot = "Assets/Resources/Data/Effects/";
    const string EnvTexturePath = "Assets/Resources/Data/SysTextures/GoldCubes/s-07-1.png";

    static readonly (string effectClass, string emitterName, string meshName)[] HeroWingEmitters =
    {
        ("e_u092_i", "MeshEmitter1", "hero_bow_acc01"),
        ("e_u092_f", "MeshEmitter31", "hero_staff_acc00"),
        ("e_u092_d", "MeshEmitter15", "hero_mace_acc00"),
    };

    [Test]
    public void Unified_mesh_shader_exposes_env_map_properties()
    {
        string shaderPath =
            "Assets/Resources/Data/Shaders/Skills/Common/MeshEmitter/L2FxUnifiedMeshEmitter.shader";
        string text = File.ReadAllText(shaderPath);
        StringAssert.Contains("_EnvMap", text);
        StringAssert.Contains("_HasEnv", text);
        StringAssert.Contains("_SelfIllumEnvMap", text);
        StringAssert.Contains("_HasSelfIllumEnv", text);

        Shader shader = Shader.Find(L2EffectGeneratorMaterialConfigurator.MeshShaderName);
        Assert.IsNotNull(shader);
        Material mat = new Material(shader);
        try
        {
            Assert.IsTrue(mat.HasProperty("_EnvMap"));
            Assert.IsTrue(mat.HasProperty("_HasEnv"));
            Assert.IsTrue(mat.HasProperty("_SelfIllumEnvMap"));
            Assert.IsTrue(mat.HasProperty("_HasSelfIllumEnv"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
        }
    }

    [Test]
    public void Committed_ue2_chain_resolves_GoldCubeFX_env_for_hero_and_quest_shaders()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetPackageChainProps(
                "LineageEffectsTextures",
                "QuestGuide00",
                out var questProps));
        L2Ue2MaterialChain.Eval quest = L2Ue2MaterialChain.Evaluate(
            "LineageEffectsTextures",
            "QuestGuide00",
            questProps);
        Assert.IsEmpty(quest.Errors, string.Join("; ", quest.Errors));
        Assert.AreEqual("s-07-1", L2Ue2MaterialChain.ShortName(quest.EnvTexture));
        Assert.AreEqual(1, quest.EnvMapType);

        Assert.IsTrue(
            L2TwoSidedMaterials.TryGetPackageChainProps(
                "LineageEffectsTextures",
                "fx_m_t0147_s",
                out var heroProps));
        L2Ue2MaterialChain.Eval hero = L2Ue2MaterialChain.Evaluate(
            "LineageEffectsTextures",
            "fx_m_t0147_s",
            heroProps);
        Assert.IsEmpty(hero.Errors, string.Join("; ", hero.Errors));
        Assert.AreEqual("fx_m_t0147", hero.DiffuseTexture);
        Assert.AreEqual("s-07-1", L2Ue2MaterialChain.ShortName(hero.EnvTexture));
        Assert.AreEqual("s-07-1", L2Ue2MaterialChain.ShortName(hero.SelfIllumEnvTexture));
        Assert.IsTrue(hero.ModulateSpecular2X);
    }

    [Test]
    public void Mesh_resolver_binds_specular_and_self_illum_env_for_fx_m_t0147_meshes()
    {
        foreach ((string _, string __, string meshName) in HeroWingEmitters)
        {
            string meshRef = "StaticMesh'LineageEffectsStaticmeshes.Hero." + meshName + "'";
            L2EffectMeshPackageBinding binding = L2EffectMeshMaterialResolver.Ensure(meshRef);
            Assert.IsTrue(binding.HasSpecularEnv, meshName + " missing specular env");
            Assert.IsTrue(binding.HasSelfIllumEnv, meshName + " missing self-illum env");
            Assert.AreEqual("s-07-1", binding.SpecularEnvTextureName);
            Assert.AreEqual(1, binding.SpecularEnvMapType);
            Assert.IsTrue(binding.ModulateSpecular2X);
        }
    }

    [Test]
    public void Baked_hero_wing_mesh_materials_match_generator_env_shading()
    {
        Texture2D env = AssetDatabase.LoadAssetAtPath<Texture2D>(EnvTexturePath);
        Assert.IsNotNull(env, EnvTexturePath);

        var mismatches = new List<string>();
        foreach ((string effectClass, string emitterName, string meshName) in HeroWingEmitters)
        {
            string matPath = EffectsRoot + effectClass + "/" + emitterName + ".mat";
            Material baked = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(baked, matPath);

            string ucPath = EffectsRoot + effectClass + "/" + effectClass + ".uc";
            Assert.IsTrue(
                L2EffectUcEmitterParser.TryParseFileInfo(ucPath, out UcFileInfo info, out string err),
                ucPath + ": " + err);
            UcEmitterDefinition emitter = info.Emitters.Find(e => e.EmitterName == emitterName);
            Assert.IsNotNull(emitter, effectClass + ": emitter " + emitterName);

            Material expected = new Material(baked.shader);
            try
            {
                L2EffectGeneratorMaterialConfigurator.Configure(
                    expected,
                    emitter,
                    null,
                    null,
                    effectClass,
                    info.ExtendsClass);
                if (Mathf.Abs(expected.GetFloat("_HasEnv") - 1f) > 1e-4f)
                    mismatches.Add(matPath + " _HasEnv expected 1 got " + baked.GetFloat("_HasEnv"));
                if (Mathf.Abs(expected.GetFloat("_HasSelfIllumEnv") - baked.GetFloat("_HasSelfIllumEnv")) > 1e-4f)
                    mismatches.Add(matPath + " _HasSelfIllumEnv mismatch");
                if (Mathf.Abs(expected.GetFloat("_EnvMapType") - baked.GetFloat("_EnvMapType")) > 1e-4f)
                    mismatches.Add(matPath + " _EnvMapType mismatch");
                if (baked.GetTexture("_EnvMap") != env)
                    mismatches.Add(matPath + " _EnvMap not s-07-1");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(expected);
            }
        }

        Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
    }
}