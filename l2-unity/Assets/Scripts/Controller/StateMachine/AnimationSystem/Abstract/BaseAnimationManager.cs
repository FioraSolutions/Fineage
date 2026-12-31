using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Rendering.DebugUI;

public abstract partial class BaseAnimationManager
{
    /// <summary>
    /// Per-pawn <see cref="IAnimationManager"/> binding during <see cref="RegisterController"/>.
    /// Only <see cref="AnimationManager"/> exists today; a new subclass must expose a real manager.
    /// </summary>
    protected abstract IAnimationManager BindableAnimationManager { get; }

    protected Dictionary<int, AnimationModel> _animationControllers;
    protected Dictionary<int, string[]> _recentAnimationNames;
    protected Dictionary<int, string[]> _recentMonsterAnimationNames;
    /// <summary>Single owner of each pawn's animation track (lease per phase, generation per pawn).</summary>
    protected readonly TrackOwnerRegistry _tracks = new TrackOwnerRegistry();




}
