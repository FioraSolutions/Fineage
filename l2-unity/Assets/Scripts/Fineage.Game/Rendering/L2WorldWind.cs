using UnityEngine;

/// <summary>
/// One wind for every UE2 foliage: tree crowns (L2/World/Tree*) and deco grass (L2Grass).
/// The shaders read the same globals, so grass and crowns always move together, which is
/// what the original client did. Strength and speed are authored knobs, direction is a
/// world-space XZ vector; the shaders only use the vector's <c>w</c> as the window.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2WorldWind : MonoBehaviour
{
    public const string DirectionGlobal = "_L2WindDirection";
    public const string VectorGlobal = "_L2WindVector";
    public const string GrassWindStrengthGlobal = "_Wind_Stength";
    public const string GrassMovementGlobal = "_WindMovement";

    static readonly int DirectionId = Shader.PropertyToID(DirectionGlobal);
    static readonly int VectorId = Shader.PropertyToID(VectorGlobal);
    static readonly int GrassStrengthId = Shader.PropertyToID(GrassWindStrengthGlobal);
    static readonly int GrassMovementId = Shader.PropertyToID(GrassMovementGlobal);

    public static L2WorldWind Instance { get; private set; }

    [Tooltip("World-space XZ direction the crowns lean towards. Y is ignored.")]
    public Vector2 direction = new Vector2(1f, 0.35f);

    [Tooltip("Gust multiplier on top of each material's own amplitude. 0 = still air.")]
    [Range(0f, 2f)]
    public float strength = 1f;

    [Tooltip("Wind window multiplier on the original sway rate; 1 = the ShaderGraph rate before 997480fe24.")]
    [Range(0.01f, 2f)]
    public float speed = 1f;

    [Tooltip("Fallback grass sway when a Deco material leaves _Sway_Intensity at 0.")]
    [Range(0f, 1f)]
    public float grassSwayIntensity = 0.1f;

    void OnEnable()
    {
        Instance = this;
        Push();
    }

    void OnDisable()
    {
        if (Instance == this)
        {
            Instance = null;
            // Flat wind instead of a hidden default: a still world is an explicit choice.
            Shader.SetGlobalVector(DirectionId, Vector4.zero);
            Shader.SetGlobalVector(VectorId, Vector4.zero);
        }
    }

    void Update()
    {
        Push();
    }

    void Push()
    {
        Vector2 dir = direction;
        if (dir.sqrMagnitude < 0.0001f)
            dir = Vector2.right;
        dir.Normalize();

        float gust = Mathf.Max(0f, strength);
        float window = Mathf.Max(0.01f, speed);

        Shader.SetGlobalVector(DirectionId, new Vector4(dir.x, dir.y, gust, window));
        Shader.SetGlobalVector(VectorId, new Vector4(dir.x * gust, 0f, dir.y * gust, window));

        // Deco grass reads its own two properties; keep the same gust so they line up.
        Shader.SetGlobalFloat(GrassStrengthId, gust);
        Shader.SetGlobalVector(
            GrassMovementId,
            new Vector4(dir.x * window * grassSwayIntensity, dir.y * window * grassSwayIntensity, 0f, 0f));
    }
}
