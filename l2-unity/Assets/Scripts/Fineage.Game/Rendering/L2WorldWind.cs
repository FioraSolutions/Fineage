using UnityEngine;

/// <summary>
/// Shader wind for UE2 deco grass (<see cref="L2Ue2MaterialApply.GrassShaderName"/>).
/// StaticMesh trees use <see cref="L2StaticMeshSwaySystem"/> instead.
/// All grass timing/amplitude scaling lives in <see cref="L2DecoGrassWindGlobals"/>.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2WorldWind : MonoBehaviour
{
    public static L2WorldWind Instance { get; private set; }

    void OnEnable()
    {
        Instance = this;
        Push();
    }

    void OnDisable()
    {
        if (Instance == this)
            Instance = null;
    }

    void Update()
    {
        L2DecoGrassWindSystem.Tick(Time.deltaTime);
        Push();
    }

    void Push() => L2DecoGrassWindGlobals.PushShaderGlobals();
}