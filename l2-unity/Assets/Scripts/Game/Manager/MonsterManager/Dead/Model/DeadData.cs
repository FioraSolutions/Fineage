using System.Collections.Generic;
using UnityEngine;

public class DeadData
{
    private readonly Entity _entity;
    private readonly ObjectType _poolType;
    private float _elapsed;
    private Material[][] _instances;
    private Material[][] _sharedBackup;
    private Renderer[] _renderers;
    private bool _begun;

    public DeadData(Entity entity, ObjectType poolType)
    {
        _entity = entity;
        _poolType = poolType;
    }

    public Entity GetEntity()
    {
        return _entity;
    }

    public ObjectType PoolType
    {
        get { return _poolType; }
    }

    public int FadeKey
    {
        get { return _entity != null && _entity.gameObject != null ? _entity.gameObject.GetInstanceID() : 0; }
    }

    public int GetIdEntity()
    {
        return _entity != null && _entity.Identity != null ? _entity.Identity.Id : 0;
    }

    public bool IsValid()
    {
        return _entity != null && _entity.gameObject != null;
    }

    public float Elapsed
    {
        get { return _elapsed; }
    }

    public void AddElapsed(float dt)
    {
        _elapsed += dt;
    }

    public bool TryBeginFade(L2ActorFade fade, List<Renderer> effectRecoveredScratch)
    {
        if (_begun)
        {
            return true;
        }

        if (!IsValid() || fade == null)
        {
            return false;
        }

        if (effectRecoveredScratch != null)
        {
            effectRecoveredScratch.Clear();
        }

        CorpseFadeDespawnPrep.Prepare(_entity, effectRecoveredScratch);
        _begun = fade.TryBegin(_entity, 255, out _renderers, out _instances, out _sharedBackup);
        return _begun;
    }

    public void SetAlphaByte(L2ActorFade fade, byte alphaByte)
    {
        if (fade == null)
        {
            return;
        }

        fade.SetAlphaByte(_instances, alphaByte);
    }

    public void RestoreFadeMaterials(L2ActorFade fade)
    {
        if (!_begun || fade == null || _renderers == null)
        {
            return;
        }

        fade.Restore(_renderers, _sharedBackup, _instances);
        _begun = false;
        _renderers = null;
        _instances = null;
        _sharedBackup = null;
    }
}