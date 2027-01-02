using System;

/// <summary>
/// TerrainInfo deco grass wind state per Interlude <c>DecoInfo</c> and <c>Env.int</c> [WIND]
/// (<c>Speed</c> / <c>Accel</c>). Shader displacement uses material <c>_WindMovement</c> /
/// <c>_Wind_Stength</c>; CPU integrates gust speed from env data (not authored scene knobs).
/// </summary>
public static class L2DecoGrassWindStep
{
    /// <summary>UE rotator units per degree (65536 per turn).</summary>
    public const float RotatorUnitsPerDegree = 65536f / 360f;

    /// <summary>Retail Interlude <c>Env.int</c> [WIND] <c>Speed</c> at rest (committed <c>env-wind.ini</c>).</summary>
    public const float RetailEnvWindSpeed = 48f;

    /// <summary>Retail Interlude <c>Env.int</c> [WIND] <c>Accel</c> (committed <c>env-wind.ini</c>).</summary>
    public const float RetailEnvWindAccel = 4f;

    /// <summary>One scalar gust clock shared by visible deco (retail updates every <c>DecoInfo</c>).</summary>
    public struct GlobalState
    {
        public float CurrentSpeed;
    }

    /// <summary>Subset of <c>TerrainInfo.DecoInfo</c> used for wind (see <c>TerrainInfo.uc</c>).</summary>
    public struct DecoInfo
    {
        public int OrigYawRotator;
        public int VertexPos;
        public int Distance;
        public float Speed;
        public float Accel;
    }

    public static GlobalState CreateGlobalAtRest(float envSpeed, bool defaultWind)
    {
        return new GlobalState
        {
            CurrentSpeed = defaultWind ? envSpeed : 0f,
        };
    }

    /// <summary>Spawn-time init for a generated deco instance (deterministic from quad placement).</summary>
    public static DecoInfo CreateDecoInfo(float yawDegrees, int quadX, int quadY, int spawnIndex, float envAccel)
    {
        int yawRotator = (int)Math.Round(yawDegrees * RotatorUnitsPerDegree);
        unchecked
        {
            int vertexPos = (int)(quadX * 73856093u ^ quadY * 19349663u ^ (uint)spawnIndex * 83492791u);
            return new DecoInfo
            {
                OrigYawRotator = yawRotator,
                VertexPos = vertexPos,
                Distance = 0,
                Speed = 0f,
                Accel = envAccel,
            };
        }
    }

    /// <summary>
    /// Integrate env wind speed toward <paramref name="targetSpeed"/> with constant acceleration
    /// <paramref name="envAccel"/> (units per second squared, retail <c>Accel=4</c>).
    /// </summary>
    public static void StepGlobal(ref GlobalState state, float targetSpeed, float envAccel, float deltaSeconds)
    {
        if (deltaSeconds <= 0f || envAccel <= 0f || targetSpeed < 0f)
            return;

        float current = state.CurrentSpeed;
        if (current < targetSpeed)
        {
            current += envAccel * deltaSeconds;
            if (current > targetSpeed)
                current = targetSpeed;
        }
        else if (current > targetSpeed)
        {
            current -= envAccel * deltaSeconds;
            if (current < targetSpeed)
                current = targetSpeed;
        }

        state.CurrentSpeed = current;
    }

    /// <summary>
    /// Writes integrated gust <c>Speed</c> / env <c>Accel</c> back into a <c>DecoInfo</c> record.
    /// </summary>
    public static void ApplyEnvToDecoInfo(ref DecoInfo deco, in GlobalState global, float envAccel)
    {
        deco.Accel = envAccel;
        deco.Speed = global.CurrentSpeed;
    }

    /// <summary>Shader timing scale: current gust speed relative to retail <c>Speed=48</c>.</summary>
    public static float MovementScale(float currentSpeed, float retailEnvSpeed)
    {
        if (retailEnvSpeed <= 0f)
            return 0f;
        return currentSpeed / retailEnvSpeed;
    }
}