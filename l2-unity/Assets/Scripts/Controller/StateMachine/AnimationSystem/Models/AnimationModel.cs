using System;
using UnityEngine;
using UnityEngine.InputSystem.XR;

public class AnimationModel
{
    private IAnimationController _controller;
    private ILocomotionActor _actor;
    private Type _typeController;
    private AnimationEventsBase _eventSource;
    private bool _isSubscribedToInternalEvents;

    public event Action<string, int> OnAnimationFinishedWithId;


    public AnimationModel(IAnimationController controller , ILocomotionActor actor)
    {
        _controller = controller;
        _actor = actor ?? throw new ArgumentNullException(nameof(actor), "[AnimationModel] no locomotion actor for controller " + controller);
        _typeController = controller.GetType();
        _eventSource = controller as AnimationEventsBase;
    }

  

    public IAnimationController GetController() => _controller;
    public ILocomotionActor GetActor() => _actor;
    /// <summary>The world Entity behind the actor; null for the char-select pawn.</summary>
    public Entity GetEntity() => _actor as Entity;
    public new Type GetType() => _typeController;

  

    public AnimationEventsBase GetEvents() => _eventSource;

    public void SubscribeToInternalEvents()
    {
        if (_isSubscribedToInternalEvents)
        {
            return;
        }

        if (_eventSource != null)
        {
            // Подписываемся на базовое событие из AnimationEventsBase
            _eventSource.OnAnimationFinished += HandleBaseAnimationFinished;
            _isSubscribedToInternalEvents = true;
        }
    }

 
    private void HandleBaseAnimationFinished(string animName)
    {
        int objectId = _actor.LocomotionObjectId;
        OnAnimationFinishedWithId?.Invoke(animName, objectId);
    }

    public void Dispose()
    {
        if (_eventSource != null && _isSubscribedToInternalEvents)
        {
            _eventSource.OnAnimationFinished -= HandleBaseAnimationFinished;
            _isSubscribedToInternalEvents = false;
        }
    }

}
