
using UnityEngine;

public partial class NpcEntity : NetworkEntity
{
    public override void Initialize()
    {
        base.Initialize();
        _characterController = GetComponent<CharacterController>();
        CrowdAnimTest.KeepAnimatorUpdating(gameObject);
        EntityLoaded = true;
    }

    protected override void OnDeath()
    {
        base.OnDeath();
        _networkAnimationReceive.SetAnimationProperty((int)NpcAnimationEvent.Death, 1f, true);
    }

    public override void OnStopMoving()
    {
        if (_networkAnimationReceive.GetAnimationProperty((int)NpcAnimationEvent.Atk01) == 0f)
        {
            _networkAnimationReceive.SetAnimationProperty((int)NpcAnimationEvent.Wait, 1f);
        }
        else
        {
            _networkAnimationReceive.SetAnimationProperty((int)NpcAnimationEvent.Wait, 1f);
        }
    }

    public void OnStopL2jMoving()
    {
        PlayNpcLocomotion(_wait);
    }
}
