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
    }

    public EntityHandle RegisterController(int objectId, IAnimationController controller , ILocomotionActor actor)
    {
        // One contract: a new model is a new pawn generation. Re-registering a live objectId retires
        // the old generation first (its run/phase end Cancelled, its model stops delivering finish
        // events), then the new model is registered as the next generation and subscribes afresh.
        RetirePawn(objectId, "re-registered");
        if (_animationControllers.TryGetValue(objectId, out AnimationModel retired) && retired != null)
        {
            if (retired.GetController() is BaseAnimationController outgoing)
                outgoing.ClearSpawnIdentity();
            UnsubscribeRetiredModel(retired);
        }
        _animationControllers[objectId] = new AnimationModel(controller , actor);
        EntityHandle handle = _tracks.Register(objectId);
        if (controller is BaseAnimationController body)
        {
            body.SetObjectId(objectId);
            body.SetAnimationManager(BindableAnimationManager);
            if (actor is UserEntity || actor is PlayerEntity)
                body.SetCharacterRace(((Entity)actor).RaceId);
        }
        else
            controller.SetInt(AnimatorUtils.OBJECT_ID, objectId);
        AnimationEventForwarder.BindAnimator(controller);
        return handle;
    }

    /// <summary>
    /// The one end of a pawn generation's cast (#2226): despawn (<see cref="UnregisterController"/>) and a new model / session
    /// registering the same objectId both retire the generation here, so the caster's cast lease, animation hold and cast
    /// bar are released through <see cref="MagicSkillPresentation.ReleaseCaster"/> and a stale lease can never outlive its
    /// pawn (a later session's character with the same objectId starts unlocked). Only a currently registered
    /// generation has anything to retire; the run and phase of the track are ended by the registry itself.
    /// </summary>
    void RetirePawn(int objectId, string reason)
    {
        if (_tracks.TryGetHandle(objectId, out EntityHandle current))
            MagicSkillPresentation.ReleaseCaster(objectId, "pawn-" + reason + " " + current);
    }

    public void RetireUnanimated(int objectId)
    {
        // A pawn without a controller has no track generation to end, but may still own the cast lease: same release as RetirePawn.
        MagicSkillPresentation.ReleaseCaster(objectId, "pawn-despawn-unanimated");
    }

    public void UnregisterController(EntityHandle expected)
    {
        // Only the generation the caller registered: a late teardown of an older model after a newer
        // RegisterController of the same objectId touches nothing.
        if (!_tracks.IsCurrent(expected))
            return;

        int objectId = expected.ObjectId;
        RetirePawn(objectId, "despawn");
        if (_animationControllers.TryGetValue(objectId, out AnimationModel retired) && retired != null)
        {
            if (retired.GetController() is BaseAnimationController body)
                body.ClearSpawnIdentity();
            UnsubscribeRetiredModel(retired);
        }
        _animationControllers.Remove(objectId);
        _recentAnimationNames.Remove(objectId);
        _recentMonsterAnimationNames.Remove(objectId);

        // Despawn must end the run awaiting this pawn's phase, not drop the task on the floor: a
        // dropped await leaves the run and its cast channel alive for an entity that is gone.
        // The registry drops the live lease and ends this generation before the awaiting run
        // resumes (continuations are asynchronous), so its exit never sees stale state.
        // Idempotent: a second teardown (or one for a pawn never registered) is a no-op.
        _tracks.Unregister(expected);
    }

    /// <summary>A retired model (despawn or replacement) must stop delivering finish events.</summary>
    protected virtual void UnsubscribeRetiredModel(AnimationModel model)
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
