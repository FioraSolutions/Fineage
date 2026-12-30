using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

public partial class L2GameUI : IGameHudUi
{
    [Inject] ILocalPlayerSlot _zoneTitleLocalPlayer;
    [Inject] World _zoneTitleWorld;

    ZoneNameBannerOverlay _zoneTitleBanner;

    public bool TryGetHudDocument(out UIDocument document)
    {
        document = GetComponent<UIDocument>();
        return document != null;
    }

    void EnsureZoneTitleBanner()
    {
        _zoneTitleBanner = GetComponent<ZoneNameBannerOverlay>();
        if (_zoneTitleBanner == null)
            _zoneTitleBanner = gameObject.AddComponent<ZoneNameBannerOverlay>();
        _zoneTitleBanner.BindHud(this);
        ZoneTransitionPacketServices.Bind(banner: _zoneTitleBanner);

        if (_zoneTitleWorld == null || _zoneTitleLocalPlayer == null)
            return;

        ZoneTransitionService service = _zoneTitleWorld.GetComponent<ZoneTransitionService>();
        if (service == null)
            service = _zoneTitleWorld.gameObject.AddComponent<ZoneTransitionService>();
        service.Use(_zoneTitleLocalPlayer, _zoneTitleBanner);
    }
}