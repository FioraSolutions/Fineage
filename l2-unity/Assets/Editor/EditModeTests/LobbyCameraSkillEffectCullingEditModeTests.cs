using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2788: lobby cameras must cull layer SkillEffect so L2FxCompositor draws world emitters.</summary>
public sealed class LobbyCameraSkillEffectCullingEditModeTests
{
    /// <summary>Baked CharSelect / race lobby cameras in l2_lobby.unity (layers 0–16 only).</summary>
    const int BakedCharSelectCullingMask = 131071;

    const int ExpectedWithSkillEffect = 393215;

    readonly List<GameObject> _spawned = new List<GameObject>();

    GameObject Track(GameObject go)
    {
        _spawned.Add(go);
        return go;
    }

    [TearDown]
    public void TearDown()
    {
        LoginLobbyPresentation.LeaveLoginFlow();
        for (int i = 0; i < _spawned.Count; i++)
        {
            GameObject go = _spawned[i];
            if (go == null)
                continue;
            foreach (Camera cam in go.GetComponentsInChildren<Camera>(true))
            {
                if (cam != null)
                    cam.enabled = false;
            }
            Object.DestroyImmediate(go);
        }
        _spawned.Clear();
        LobbyAccountRenderSettings.Release();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.None);
    }

    [Test]
    public void EnsureCullingMaskIncludesSkillEffect_adds_only_layer_18_and_is_idempotent()
    {
        int once = L2FxCompositorLayers.EnsureCullingMaskIncludesSkillEffect(BakedCharSelectCullingMask);
        Assert.AreEqual(ExpectedWithSkillEffect, once);
        Assert.AreEqual(L2FxCompositorLayers.SkillEffectLayerBit, once & L2FxCompositorLayers.SkillEffectLayerBit);
        Assert.AreEqual(0, once & (1 << 17), "LoginBG (17) must stay off the baked CharSelect mask");
        Assert.AreEqual(
            once,
            L2FxCompositorLayers.EnsureCullingMaskIncludesSkillEffect(once),
            "Second apply must not change the mask");
    }

    [Test]
    public void EnsureCameraSeesSkillEffect_on_camera_matches_mask_helper()
    {
        var go = Track(new GameObject("CharSelect"));
        var cam = go.AddComponent<Camera>();
        cam.cullingMask = BakedCharSelectCullingMask;

        LobbyPresentation.EnsureCameraSeesSkillEffect(cam);
        Assert.AreEqual(ExpectedWithSkillEffect, cam.cullingMask);

        LobbyPresentation.EnsureCameraSeesSkillEffect(cam);
        Assert.AreEqual(ExpectedWithSkillEffect, cam.cullingMask);
    }

    [Test]
    public void LoginForestPresenter_restore_keeps_skill_effect_after_vista_round_trip()
    {
        var loginGo = Track(new GameObject("Login"));
        var loginCam = loginGo.AddComponent<Camera>();
        loginCam.cullingMask = BakedCharSelectCullingMask;

        LoginLobbyPresentation.EnterForestLogin(loginCam);
        Assert.AreEqual(ExpectedWithSkillEffect, loginCam.cullingMask);

        LoginLobbyPresentation.EnterAccountLobby(loginCam);
        LoginLobbyPresentation.EnterForestLogin(loginCam);
        Assert.AreEqual(ExpectedWithSkillEffect, loginCam.cullingMask);
    }

    [Test]
    public void LoginCameraManager_switch_applies_skill_effect_to_baked_mask()
    {
        var root = Track(new GameObject("LoginCameras"));
        var manager = root.AddComponent<LoginCameraManager>();

        var charSelectGo = new GameObject("CharSelect");
        charSelectGo.transform.SetParent(root.transform);
        var charSelectCam = charSelectGo.AddComponent<Camera>();
        charSelectCam.cullingMask = BakedCharSelectCullingMask;

        manager.SwitchCamera(charSelectCam);
        Assert.AreEqual(ExpectedWithSkillEffect, charSelectCam.cullingMask);
    }
}