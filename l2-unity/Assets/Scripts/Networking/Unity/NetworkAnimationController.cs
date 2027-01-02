using System.Collections.Generic;
using UnityEngine;

public class NetworkAnimationController : BaseAnimationController {
    string _deferredCrossfadeState;
    float? _deferredCrossfadeDuration;

    public override void Initialize() {
        base.Initialize();
    }

    internal void QueueDeferredCreatureCrossfade(string stateName, float? fixedDuration)
    {
        if (string.IsNullOrEmpty(stateName))
            return;
        _deferredCrossfadeState = stateName;
        _deferredCrossfadeDuration = fixedDuration;
    }

    void OnEnable()
    {
        if (string.IsNullOrEmpty(_deferredCrossfadeState))
            return;

        string state = _deferredCrossfadeState;
        float? duration = _deferredCrossfadeDuration;
        _deferredCrossfadeState = null;
        _deferredCrossfadeDuration = null;
        MonsterCrossFade.TryPlayRaw(this, state, duration);
    }
}