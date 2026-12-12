using UnityEngine;

public sealed partial class ParticleStreamDriver : EffectPart, IParticleEmitterV2
{
    public void Bind(ParticleGroupAuthoring authoring)
    {
        _authoring = authoring;
        _runtime ??= new ParticleStreamRuntime(this);
        _runtime.Bind(authoring);
        _runtime.SetVisible(_streamVisible);
        _bound = true;
    }

    public void SetStreamVisible(bool visible)
    {
        _streamVisible = visible;
        _runtime?.SetVisible(visible);
    }

    /// <summary>
    /// Host owns the lifetime: no emission window, so the stream runs until Stop/destroy.
    /// The driver reuses the same authoring struct as ParticleGroupV2, where
    /// hostOwnedEmission already means "emissionEndsAt = +inf".
    /// </summary>
    public void BindHostOwnedEmission()
    {
        _hostOwnedEmission = true;
        _authoring.hostOwnedEmission = true;
        _hasExternalEmissionWindow = false;
        _lifetimePolicy = ParticleLifetimePolicy.Authored;
    }

    public override void Setup(EffectSettings settings, MagicCastData castData)
    {
        _settings = settings;
        _castData = castData;
        RecaptureAuthoring();
        ResolveEmissionWindow(settings, castData);
    }
}
