using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Play Mode startup regressions: audio packet bind when Menu already has Sound,
/// cooldown preload, and ModelTable materials for known startup armor/npc rows.
/// </summary>
public sealed class PlayModeLocalStartupFixEditModeTests
{
    const float AppContainerWaitSeconds = 30f;
    GameObject _bootHost;
    GameObject _menuSound;

    static readonly string[] StartupMaterialTokens =
    {
        "MShaman.MShaman_m007_t83_b",
        "MMagic.MMagic_m006_t1006_l",
        "LineageFaceTex.ffighter.FFighter_m000_t02_f",
        "LineageNPCsTex.heart_of_warding_t00",
    };

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        yield return new ExitPlayMode();
    }

    [TearDown]
    public void TearDownCleanup()
    {
        AppLifetimeScope[] scopes = Object.FindObjectsByType<AppLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                DiBootstrap.ForgetAppScope(scopes[i]);
        }

        if (_menuSound != null)
        {
            Object.Destroy(_menuSound);
            _menuSound = null;
        }

        if (_bootHost != null)
        {
            Object.Destroy(_bootHost);
            _bootHost = null;
        }

        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                Object.Destroy(scopes[i].gameObject);
        }

        App.Container = null;
        App.GameContainer = null;
    }

    [UnityTest]
    public IEnumerator EnsureSession_binds_packet_services_when_menu_sound_is_inactive()
    {
        yield return null;

        GameObject prefab = Resources.Load<GameObject>(AudioSessionRules.SoundPrefabResourcesPath);
        Assert.IsNotNull(prefab, "Sound prefab required for test setup");
        _menuSound = Object.Instantiate(prefab);
        _menuSound.SetActive(false);

        AudioSessionBootstrap.EnsureSession();

        Assert.IsNotNull(AudioPacketServices.Service, "AudioPacketServices must bind with pre-placed inactive Sound");
        Assert.Greater(Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, 0);
    }

    [Test]
    public void LoadAllCoolTime_does_not_throw_when_frames_exist()
    {
        var icons = new IconManager();
        const BindingFlags nonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(IconManager).GetMethod("LoadAllCoolTime", nonPublic).Invoke(icons, null);
        Assert.Greater(icons.GetSizeOtherCoolTime(), 300);
    }

    [UnityTest]
    public IEnumerator ModelTable_resolves_startup_material_tokens()
    {
        yield return null;

        _bootHost = new GameObject("LocalStartupMaterialBoot");
        _bootHost.AddComponent<SceneLoader>();
        _bootHost.AddComponent<LoginClient>();
        _bootHost.AddComponent<GameClient>();
        _bootHost.AddComponent<GameManager>();

        AppLifetimeScope app = _bootHost.GetComponent<AppLifetimeScope>();
        float deadline = Time.realtimeSinceStartup + AppContainerWaitSeconds;
        while (app != null && app.Container == null && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsNotNull(app?.Container, "AppLifetimeScope must build for material probe");

        ArmorMaterialSlots.ResetReportedForTests();
        var table = new ModelTable();
        MethodInfo load = typeof(AbstractGetCache).GetMethod(
            "LoadArmorMaterial",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(load);

        for (int i = 0; i < StartupMaterialTokens.Length; i++)
        {
            string token = StartupMaterialTokens[i];
            Material material = (Material)load.Invoke(table, new object[] { token });
            Assert.IsNotNull(material, "missing .mat for startup token " + token);
        }

        ArmorMaterialSlots.SlotSet slots = ArmorMaterialSlots.Resolve(
            "startup probe",
            0,
            new List<string> { StartupMaterialTokens[0] },
            tex => (Material)load.Invoke(table, new object[] { tex }));
        Assert.AreEqual(0, slots.Errors.Count, "resolved material must not log ModelTable armor errors");
    }
}