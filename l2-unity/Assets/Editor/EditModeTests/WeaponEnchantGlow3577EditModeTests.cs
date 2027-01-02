using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3577: Env.int Opacity/Num modulate EnchantAura shell vs weapon c_u waves; shell depth follows visible aura only.
/// </summary>
public sealed class WeaponEnchantGlow3577EditModeTests
{
    readonly List<Object> _cleanup = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        string envPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Env_EnchantEffect_interlude.txt");
        Assert.IsTrue(EnchantEffectTable.TryLoadFile(envPath), "Missing Env_EnchantEffect_interlude.txt");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in _cleanup)
            if (o != null)
                Object.DestroyImmediate(o);
        _cleanup.Clear();
    }

    [Test]
    public void Shell_material_applies_Env_int_opacity_per_enchant_level()
    {
        Assert.IsTrue(EnchantEffectTable.TryGetRow(4, out EnchantEffectRow lv4));
        Assert.IsTrue(EnchantEffectTable.TryGetRow(10, out EnchantEffectRow lv10));

        Material m4 = WeaponGlowView.GetOrCreateSharedShellMaterial(4, EnchantEffectModulation.Resolve(lv4));
        Material m10 = WeaponGlowView.GetOrCreateSharedShellMaterial(10, EnchantEffectModulation.Resolve(lv10));
        Assert.IsNotNull(m4);
        Assert.IsNotNull(m10);
        Assert.AreEqual(0.1f, m4.GetFloat("_Opacity"), 1e-4f);
        Assert.AreEqual(0.7f, m10.GetFloat("_Opacity"), 1e-4f);
        Assert.Greater(m10.GetFloat("_Opacity"), m4.GetFloat("_Opacity"));
    }

    [Test]
    public void WeaponGlowView_scales_c_u_emission_by_Env_int_Num_before_setup()
    {
        Dictionary<int, WeaponGlowSpec> specs = LoadWeapongrpSpecs();
        Assert.IsTrue(specs.TryGetValue(2500, out WeaponGlowSpec spec));

        ResolvedWeaponGlow lv7 = WeaponGlowResolver.Resolve(spec, 7);
        Assert.IsTrue(lv7.ShowEffect);
        Assert.AreEqual(0.3f, lv7.Modulation.EffectCountScale, 1e-4f);

        var go = new GameObject("weapon-glow-3577");
        _cleanup.Add(go);
        WeaponGlowView view = go.AddComponent<WeaponGlowView>();
        view.Apply(lv7);

        Assert.IsNotNull(view.LiveEffect);
        foreach (ParticleGroupV2 g in view.LiveEffect.GetComponentsInChildren<ParticleGroupV2>(true))
        {
            var cpsField = typeof(ParticleGroupV2).GetField(
                "_countPerSecond",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var maxField = typeof(ParticleGroupV2).GetField(
                "_maxCount",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(cpsField);
            Assert.IsNotNull(maxField);
            int cps = (int)cpsField.GetValue(g);
            int max = (int)maxField.GetValue(g);
            Assert.AreEqual(Mathf.Max(1, Mathf.RoundToInt(4 * 0.3f)), cps, g.name + " cps");
            Assert.AreEqual(Mathf.Max(1, Mathf.RoundToInt(8 * 0.3f)), max, g.name + " max");
        }
    }

    static Dictionary<int, WeaponGlowSpec> LoadWeapongrpSpecs()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Weapongrp_interlude.txt");
        Assert.IsTrue(File.Exists(path), "Missing Weapongrp_interlude.txt at " + path);
        var map = new Dictionary<int, WeaponGlowSpec>();
        using (var reader = new StreamReader(path))
        {
            reader.ReadLine();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                string[] cols = line.Split('\t');
                if (WeaponGlowSpec.TryParseInterludeRow(cols, out WeaponGlowSpec row) && row.ItemId > 0)
                    map[row.ItemId] = row;
            }
        }
        return map;
    }
}