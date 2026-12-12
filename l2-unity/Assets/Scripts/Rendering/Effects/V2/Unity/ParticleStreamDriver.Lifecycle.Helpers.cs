using UnityEngine;

public sealed partial class ParticleStreamDriver : EffectPart, IParticleEmitterV2
{
    public override void PlayPart()
    {
        if (!_bound)
        {
            RecaptureAuthoring();
        }

        if (!_bound)
        {
            return;
        }

        _runtime ??= new ParticleStreamRuntime(this);
        _runtime.Bind(_authoring);
        _runtime.SetVisible(_streamVisible);
        float authoredLife = Mathf.Max(0.01f, _authoring.authoredParticleLife);
        if (authoredLife <= 0.011f)
        {
            authoredLife = _runtime.ReadParticleLifetime(_authoring.duration);
        }

        float particleLife = authoredLife;
        if (_authoring.stretchParticleLifeToWindow &&
            _emissionWindow > authoredLife + 1e-4f)
        {
            particleLife = _emissionWindow;
            _lifetimePolicy = ParticleLifetimePolicy.StretchParticleLifetimeToCast;
        }

        _authoring.authoredParticleLife = authoredLife;
        _authoring.targetParticleLife = particleLife;
        _authoring.hostOwnedEmission |= _hostOwnedEmission;
        _runtime.Bind(_authoring);
        float emitWindow = _hostOwnedEmission
            ? float.PositiveInfinity
            : Mathf.Max(_emissionWindow, particleLife);
        _runtime.Start(Now(), emitWindow, particleLife);
    }

    public void SetEmissionWindow(float windowSeconds, EmitterStopMode stopMode)
    {
        _hasExternalEmissionWindow = true;
        _emissionWindow = Mathf.Max(0.01f, windowSeconds);
        _authoring.instantKillAtCastEnd = stopMode == EmitterStopMode.Kill;
        _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
    }

    public override void StopPart()
    {
        if (_runtime == null)
        {
            return;
        }

        _runtime.Stop(_runtime.InstantKillAtCastEnd ? EmitterStopMode.Kill : EmitterStopMode.Drain);
    }
}
