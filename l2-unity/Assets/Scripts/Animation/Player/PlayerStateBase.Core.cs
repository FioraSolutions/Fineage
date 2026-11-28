using UnityEngine;
using static UnityEngine.Rendering.DebugUI;

public partial class PlayerStateBase : StateMachineBehaviour
{
    [SerializeField] protected bool _enabled = true;

    public void LoadComponents(Animator animator)
    {
        if (_entity == null)
        {
            _entity = animator.transform.parent.GetComponent<Entity>();
            if (_entity == null)
                _entity = animator.GetComponentInParent<Entity>();
        }

        if (_entity == null || _entity is UserEntity)
        {
            if (_entity == null)
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "PlayerStateBase: no Entity on animator hierarchy animator=" + animator.name);
            }

            _enabled = false;
            return;
        }

        if (_gear == null)
            _gear = _entity.GetComponent<PlayerGear>();

        if (_audioHandler == null)
        {
            _audioHandler = animator.gameObject.GetComponent<CharacterAnimationAudioHandler>();
            if (_audioHandler == null)
                _audioHandler = animator.GetComponentInParent<CharacterAnimationAudioHandler>();
        }

        if (_animator == null)
            _animator = animator;
    }
}
