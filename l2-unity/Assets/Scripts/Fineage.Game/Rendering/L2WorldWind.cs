using UnityEngine;

/// <summary>
/// Shader wind for UE2 deco grass (L2Grass reads <c>_Wind_Stength</c> / <c>_WindMovement</c>).
/// StaticMesh trees do not use this: the original turns the whole actor through FWind::Sway,
/// see <see cref="L2StaticMeshSwaySystem"/>. The terrain deco path (DecoInfo) is still authored
/// here and is tracked separately.
/// </summary>
[DisallowMultipleComponent]
public sealed class L2WorldWind : MonoBehaviour
{
    public const string GrassWindStrengthGlobal = "_Wind_Stength";
    public const string GrassMovementGlobal = "_WindMovement";

    static readonly int GrassStrengthId = Shader.PropertyToID(GrassWindStrengthGlobal);
    static readonly int GrassMovementId = Shader.PropertyToID(GrassMovementGlobal);

    public static L2WorldWind Instance { get; private set; }

    [Tooltip("World-space XZ direction the grass leans towards. Y is ignored.")]
    public Vector2 direction = new Vector2(1f, 0.35f);

    [Tooltip("Gust multiplier for the grass. 0 = still air.")]
    [Range(0f, 2f)]
    public float strength = 1f;

    [Tooltip("Wind window multiplier on the grass sway rate.")]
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
            Instance = null;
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

        Shader.SetGlobalFloat(GrassStrengthId, gust);
        Shader.SetGlobalVector(
            GrassMovementId,
            new Vector4(dir.x * window * grassSwayIntensity, dir.y * window * grassSwayIntensity, 0f, 0f));
    }
}
