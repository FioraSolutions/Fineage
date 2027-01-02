using UnityEngine;

public partial class MonsterEntity : NetworkEntity
{
    public void OnStartL2jMoving(bool walking)
    {
       // base.OnStartMoving(walking);
        float speedAnim = walking ? Stats.ScaledAnimWalkSpeed : Stats.ScaledAnimRunSpeed;
        if (walking)
        {

        }
        else
        {
            if (!_networkAnimationReceive.GetBool(_run))
            {
                _networkAnimationReceive.SetAnimationProperty(walking ? (int)MonsterAnimationEvent.Walk : (int)MonsterAnimationEvent.Run, 1f);
            }
            
        }
        
        StartWalkAnim(walking);
    }

    private void StartWalkAnim(bool walking)
    {
        if (walking)
        {
            _networkAnimationReceive.SetBool(_walk, true);
        }
        else
        {
            if (!_networkAnimationReceive.GetBool(_run))
            {
                _networkAnimationReceive.SetBool(_run, true);
            }
            
        }
    }

    public void AttachArrowToNearestBone(GameObject attach , Vector3 hitPointCollider, Transform target , Vector3 hitDirection)
    {
        if(_gear.GetType() != typeof(MonsterGear))
        {
            // Debug.LogWarning("MonsterEntity->AttachArrowToNearestBone: gear invalid cast !!!");
            return;
        }

        MonsterGear gear = (MonsterGear)_gear;
        Transform targetBone = gear.DetermineHitSide(hitPointCollider, target);
        if (targetBone == null)
        {
            Debug.LogError("[Attack] stuck arrow could not resolve hit bone monsterId="
                + (Identity != null ? Identity.Id : 0) + " model=" + name
                + "; arrow is not parented.");
            return;
        }

        bool isSpecialBone = targetBone == gear.GetHeadBone() || targetBone == gear.GetTailBone();
        gear.SetPositionArrowRandomlyNearCenter(attach, targetBone, hitPointCollider, hitDirection, isSpecialBone);
    }

    public void OnDestroyDepends()
    {
        if (GetComponent<MonsterAnimationAudioHandler>())
            Destroy(GetComponent<MonsterAnimationAudioHandler>());
    }
}
