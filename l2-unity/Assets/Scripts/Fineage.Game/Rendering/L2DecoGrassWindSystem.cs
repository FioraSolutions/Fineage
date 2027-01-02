using UnityEngine;

/// <summary>
/// Single deco-grass wind tick: env [WIND] gust integration and shader globals for <see cref="L2Ue2MaterialApply.GrassShaderName"/>.
/// </summary>
public static class L2DecoGrassWindSystem
{
    static bool _initialized;
    static L2DecoGrassWindStep.GlobalState _global;

    public static float CurrentSpeed
    {
        get
        {
            EnsureInitialized();
            return _global.CurrentSpeed;
        }
    }

    public static void Tick(float deltaSeconds)
    {
        if (!L2DecoGrassWindEnv.TryGetLoaded(out L2DecoGrassWindEnv.Snapshot env))
            return;

        EnsureInitialized();
        L2DecoGrassWindStep.StepGlobal(ref _global, env.Speed, env.Accel, deltaSeconds);
        L2DecoGrassWindGlobals.PushShaderGlobals(_global, env);
    }

    static void EnsureInitialized()
    {
        if (_initialized)
            return;
        if (!L2DecoGrassWindEnv.TryGetLoaded(out L2DecoGrassWindEnv.Snapshot env))
            return;
        _global = L2DecoGrassWindStep.CreateGlobalAtRest(env.Speed, env.DefaultWind);
        _initialized = true;
    }

}