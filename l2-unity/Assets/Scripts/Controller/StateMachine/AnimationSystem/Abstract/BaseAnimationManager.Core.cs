using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Rendering.DebugUI;

public abstract partial class BaseAnimationManager
{
    protected BaseAnimationManager()
    {
        _animationControllers = new Dictionary<int, AnimationModel>();
        _recentAnimationNames = new Dictionary<int, string[]>();
        _recentMonsterAnimationNames = new Dictionary<int, string[]>();
        _tcsMap = new();
    }

    public void RegisterController(int objectId, IAnimationController controller , ILocomotionActor actor)
    {
        _animationControllers[objectId] = new AnimationModel(controller , actor);
        controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);
        AnimationEventForwarder.BindAnimator(controller);
    }

    public void UnregisterController(int objectId)
    {
        _animationControllers.Remove(objectId);
        _recentAnimationNames.Remove(objectId);
        _recentMonsterAnimationNames.Remove(objectId);

        // Despawn must end the run awaiting this pawn's phase, not drop the task on the floor: a
        // dropped await leaves the run and its cast channel alive for an entity that is gone.
        _tcsMap.TryGetValue(objectId, out TaskCompletionSource<PhaseAwaitResult> pending);
        _tcsMap.Remove(objectId);

        // Bookkeeping goes first: the continuation of the cancelled await may run here and must not
        // find the despawned pawn's expected finish name or subscription still registered.
        ForgetAwaitState(objectId);

        pending?.TrySetResult(PhaseAwaitResult.Cancelled);
    }

    /// <summary>
    /// Drops the per-object await bookkeeping a subclass keeps (expected finish name, event
    /// subscription) when the pawn despawns, so a later pawn with the same objectId starts clean.
    /// </summary>
    protected virtual void ForgetAwaitState(int objectId)
    {
    }

    public bool IsPlayerController(int objectId)
    {
        return _animationControllers.ContainsKey(objectId) &&
               _animationControllers[objectId].GetType() == typeof(PlayerAnimationController);
    }

    /// <summary>Registered controller is <see cref="NetworkAnimationController"/> (Npc_Basic / Monster_Basic).</summary>
    public bool IsCreatureController(int objectId)
    {
        // The dictionary stores AnimationModel, not the controller. Comparing the model type
        // to NetworkAnimationController was always false, so walk/attack clips never played.
        return _animationControllers.TryGetValue(objectId, out AnimationModel model) &&
               model.GetController() is NetworkAnimationController;
    }

    [Obsolete("Use IsCreatureController")]
    public bool IsMonsterController(int objectId) => IsCreatureController(objectId);

    public PlayerAnimationController GetPlayerController(int objectId)
    {
        if (IsPlayerController(objectId))
        {
            return _animationControllers[objectId].GetController() as PlayerAnimationController;
        }
        return null;
    }

    public IAnimationController GetRegisteredController(int objectId)
    {
        AnimationModel model = GetModel(objectId);
        return model != null ? model.GetController() : null;
    }

    public AnimationEventsBase GetAnimationEvents(int objectId)
    {
        if (_animationControllers.ContainsKey(objectId))
        {
            return _animationControllers[objectId].GetEvents();
        }
        return null;
    }

    public AnimationModel GetModel(int objectId)
    {
        AnimationModel model;
        return _animationControllers.TryGetValue(objectId, out model) ? model : null;
    }

    public Entity GetEntity(int objectId)
    {
        AnimationModel model = GetModel(objectId);
        return model != null ? model.GetEntity() : null;
    }

    public NetworkAnimationController GetCreatureController(int objectId)
    {
        if (IsCreatureController(objectId))
        {
            return _animationControllers[objectId].GetController() as NetworkAnimationController;
        }
        return null;
    }

    [Obsolete("Use GetCreatureController")]
    public NetworkAnimationController GetMonsterController(int objectId) =>
        GetCreatureController(objectId);
}
