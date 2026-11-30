using UnityEngine;

/// <summary>
/// Holds the Jungle03 far-fill material for the login camera.
/// <see cref="L2SkyBackdropFeature"/> draws it AfterRendering (HazeRing skipped)
/// only above the projected lobby_back top, so 16:9 keeps the official canopy
/// painting and rays instead of teal clear.
/// </summary>
[DisallowMultipleComponent]
public sealed class LoginJungleFillPass : MonoBehaviour
{
    const string ShaderName = "Hidden/L2/LoginJungleFill";
    const string JungleResource = "Data/Textures/L2_Lobby_T/Jungle03";
    static readonly int CardTopVId = Shader.PropertyToID("_CardTopV");

    // Official DrawScale leaves a teal gap above the card at 16:9. Measured from
    // the login capture discontinuity (card edge ≈ viewport y 0.84 from bottom).
    const float FallbackCardTopV = 0.82f;

    Material _material;
    Camera _camera;
    Renderer _lobbyBack;

    public Material FillMaterial => _material;

    public static LoginJungleFillPass Ensure(Camera camera)
    {
        if (camera == null)
        {
            Debug.LogError("[LoginJungleFill] camera is null");
            return null;
        }

        LoginJungleFillPass pass = camera.GetComponent<LoginJungleFillPass>();
        if (pass == null)
            pass = camera.gameObject.AddComponent<LoginJungleFillPass>();
        pass.Bind(camera);
        return pass;
    }

    public static Material TryGetMaterial(Camera camera)
    {
        if (camera == null)
            return null;
        LoginJungleFillPass pass = camera.GetComponent<LoginJungleFillPass>();
        if (pass == null || pass._material == null)
            return null;
        pass.PushCardTop();
        return pass._material;
    }

    public void Bind(Camera camera)
    {
        _camera = camera;
        if (_material == null)
            _material = BuildMaterial();
        _lobbyBack = FindLobbyBack();
        PushCardTop();
        if (_material != null)
            Debug.Log("[LoginJungleFill] bound Jungle03 fill on " + camera.name
                + " cardTopV=" + _material.GetFloat(CardTopVId).ToString("F3"));
    }

    void LateUpdate()
    {
        if (_material != null && _camera != null)
            PushCardTop();
    }

    void PushCardTop()
    {
        if (_material == null || _camera == null)
            return;

        if (_lobbyBack == null)
            _lobbyBack = FindLobbyBack();

        float top = FallbackCardTopV;
        if (_lobbyBack != null)
        {
            // Bounds overshoot the painted quad, so take the lower of the AABB
            // top and the measured 16:9 shortfall — never leave the gap empty.
            float boundsTop = ViewportMaxY(_camera, _lobbyBack);
            if (boundsTop > 0f)
                top = Mathf.Min(boundsTop, FallbackCardTopV);
        }
        else
            Debug.LogError("[LoginJungleFill] lobby_back missing; using fallback cardTopV="
                + FallbackCardTopV);

        _material.SetFloat(CardTopVId, Mathf.Clamp01(top));
    }

    static float ViewportMaxY(Camera camera, Renderer lobby)
    {
        Bounds b = lobby.bounds;
        Vector3 c = b.center;
        Vector3 e = b.extents;
        float maxY = -1f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);
            Vector3 v = camera.WorldToViewportPoint(p);
            if (v.z > 0f)
                maxY = Mathf.Max(maxY, v.y);
        }
        return maxY;
    }

    static Renderer FindLobbyBack()
    {
        Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] != null
                && rends[i].name.IndexOf("lobby_back", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return rends[i];
        }
        return null;
    }

    static Material BuildMaterial()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError("[LoginJungleFill] shader " + ShaderName + " missing");
            return null;
        }

        Texture2D jungle = Resources.Load<Texture2D>(JungleResource);
        if (jungle == null)
        {
            Debug.LogError("[LoginJungleFill] texture Resources/" + JungleResource + " missing");
            return null;
        }

        Material mat = new Material(shader);
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.SetTexture("_MainTex", jungle);
        mat.SetColor("_Tint", Color.white);
        mat.SetVector("_UvScale", new Vector4(1f, 1f, 0f, 0f));
        mat.SetVector("_UvOffset", Vector4.zero);
        mat.SetFloat(CardTopVId, FallbackCardTopV);
        return mat;
    }

    void OnDestroy()
    {
        if (_material != null)
        {
            Destroy(_material);
            _material = null;
        }
    }
}
