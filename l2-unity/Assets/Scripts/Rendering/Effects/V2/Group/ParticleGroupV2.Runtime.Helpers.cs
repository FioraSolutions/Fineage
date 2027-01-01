using System.Collections.Generic;
using UnityEngine;

public partial class ParticleGroupV2
{
    void EnsureRuntimeMaterialInstances()
    {
        if (_runtimeMaterialInstances != null)
        {
            return;
        }

        Renderer[] renderers = ResolveSlotRenderers();
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        var cloneBySource = new Dictionary<Material, Material>();
        var clones = new List<Material>();
        for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
        {
            Renderer renderer = renderers[rendererIndex];
            if (renderer == null)
            {
                continue;
            }

            Material[] shared = renderer.sharedMaterials;
            Material[] instanceMaterials = new Material[shared.Length];
            for (int materialIndex = 0; materialIndex < shared.Length; materialIndex++)
            {
                Material source = shared[materialIndex];
                if (source == null)
                {
                    continue;
                }

                if (!cloneBySource.TryGetValue(source, out Material clone))
                {
                    clone = new Material(source)
                    {
                        name = source.name + " (runtime override)"
                    };
                    cloneBySource.Add(source, clone);
                    clones.Add(clone);
                }

                instanceMaterials[materialIndex] = clone;
            }

            renderer.sharedMaterials = instanceMaterials;
        }

        _runtimeMaterialInstances = clones.ToArray();
    }

    Renderer[] ResolveSlotRenderers()
    {
        if (_particles != null && _particles.Length > 0)
        {
            return _particles;
        }

        return GetComponentsInChildren<Renderer>(true);
    }

    void DestroyRuntimeMaterialInstances()
    {
        if (_runtimeMaterialInstances == null)
        {
            return;
        }

        for (int i = 0; i < _runtimeMaterialInstances.Length; i++)
        {
            if (_runtimeMaterialInstances[i] != null)
            {
                Destroy(_runtimeMaterialInstances[i]);
            }
        }

        _runtimeMaterialInstances = null;
    }

    float ResolveAuthoredEmissionDurationSeconds()
    {
        if (IsHostOwnedEmission)
        {
            return _duration;
        }

        var timing = L2EffectUcEmissionDuration.FromParticleGroupV2(
            _startDelay,
            _maxCount,
            _countPerSecond,
            _automaticInitialSpawning,
            _respawnDeadParticles,
            _duration);
        if (!L2EffectUcEmissionDuration.UsesManualRateEmissionWindow(in timing))
        {
            return _duration;
        }

        return L2EffectUcEmissionDuration.ComputeEmissionDurationSeconds(in timing);
    }

    void ResolveEmissionWindow(EffectSettings settings, MagicCastData castData)
    {
        float authoredDuration = ResolveAuthoredEmissionDurationSeconds();
        if (_forceAuthoredTiming || IsHostOwnedEmission)
        {
            _lifetimePolicy = ParticleLifetimePolicy.Authored;
            _emissionWindow = Mathf.Max(0.01f, authoredDuration);
            return;
        }

        if (_hasExternalEmissionWindow)
        {
            _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
            _emissionWindow = Mathf.Max(0.01f, _emissionWindow);
            return;
        }

        if (_hasFixedDuration)
        {
            _lifetimePolicy = ParticleLifetimePolicy.Authored;
            _emissionWindow = Mathf.Max(0.01f, authoredDuration);
            return;
        }

        _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
        float fallback = Mathf.Max(0.01f, authoredDuration);
        _emissionWindow = EffectCastDurationResolver.Resolve(
            fallback,
            false,
            settings,
            castData,
            out _,
            out _);
        if (_emissionWindow < 0.01f)
        {
            _emissionWindow = fallback;
        }
    }
}
