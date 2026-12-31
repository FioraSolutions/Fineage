using System;

using System.Collections.Generic;
using System.Security.Principal;
using System.Threading.Tasks;

using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.UIElements.Experimental;
using VContainer;

public partial class World : MonoBehaviour, IWorldSpawnRegistration, IWorldEntityLookup
{
    [Inject]
    void BindItemDropPresentationRunner()
    {
        ItemDropPresentationRunner runner = GetComponent<ItemDropPresentationRunner>();
        if (runner == null)
            runner = gameObject.AddComponent<ItemDropPresentationRunner>();
        if (_itemDropPresentation != null)
            runner.Bind(_itemDropPresentation);
    }

    [Inject]
    void BindZoneTransitionPlayers(ILocalPlayerSlot players)
    {
        EnsureZoneTransition(players);
    }

    void BindZoneTransitionRunner()
    {
        EnsureZoneTransition(_localPlayer);
    }

    void EnsureZoneTransition(ILocalPlayerSlot players)
    {
        ZoneTransitionService service = GetComponent<ZoneTransitionService>();
        if (service == null)
            service = gameObject.AddComponent<ZoneTransitionService>();
        if (players == null)
            return;

        service.Use(players);
    }

    void OnDestroy() {
        if (_deadManager != null)
            _deadManager.OnCorpseFadeFinished -= CompleteCorpseFadeVisual;
        _entityWait.CancelAll();
        if (_instance == this)
            ClearPerfMetricsContext();
        _instance = null;
    }
}
