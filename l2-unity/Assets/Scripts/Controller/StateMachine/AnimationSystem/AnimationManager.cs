using System;

using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using VContainer;

public partial class AnimationManager : BaseAnimationManager , IAnimationManager
{
    protected override IAnimationManager BindableAnimationManager => this;

    private static AnimationManager _instance;
    /// <summary>One-shot miss reports of the phases this manager resolves (play and await side).</summary>
    private readonly SkillAnimationMissLog _skillAnimationMisses = new SkillAnimationMissLog(new UnityConsoleMissSink());
    private const string SP_TIME_ATK = "sptimeatk";
    private const string CAST_TRIGGER_MID = "CastMid";
    private const string CAST_TRIGGER_END = "CastEnd";
    private const string CAST_TRIGGER_SHOT = "MagicShot";
    private const string CAST_TRIGGER_END_2P = "CastEnd2P";
    private const string CAST_TRIGGER_SHOT_2P = "MagicShot2P";
    private const string SHOT_SOURCE_RUNNER = "Runner";
    private readonly IAnimationClock _clock;

    /// <summary>Production: the track runs on Unity game time (<see cref="UnityAnimationClock"/>).</summary>
    [Inject]
    public AnimationManager() : this(UnityAnimationClock.Instance)
    {
    }

    /// <summary>A manager whose phase awaits and run watchdog read <paramref name="clock"/>.</summary>
    public AnimationManager(IAnimationClock clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock), "[AnimationManager] the animation clock");
    }

    /// <summary>See <see cref="IAnimationManager.Clock"/>.</summary>
    public IAnimationClock Clock => _clock;

    [System.Obsolete("Use [Inject] IAnimationManager or AnimationPacketServices.Animations instead")]
    public static IAnimationManager Instance
    {
        get
        {
            if (_instance == null && App.HasContainer)
            {
                try
                {
                    _instance = App.Resolve<AnimationManager>();
                }
                catch
                {
                }
            }

            if (_instance == null)
                _instance = new AnimationManager();
            return _instance;
        }
    }

    //Async Wait End Event
}
