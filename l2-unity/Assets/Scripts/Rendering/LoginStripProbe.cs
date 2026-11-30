using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Temp login diagnostic: click the green strip in Game view and read the Console.
/// Logs which renderers cover that screen point, plus camera clear/fog.
/// </summary>
[DisallowMultipleComponent]
public sealed class LoginStripProbe : MonoBehaviour
{
    Camera _camera;

    public static void Ensure(Camera camera)
    {
        if (camera == null)
            return;
        LoginStripProbe probe = camera.GetComponent<LoginStripProbe>();
        if (probe == null)
            probe = camera.gameObject.AddComponent<LoginStripProbe>();
        probe._camera = camera;
        probe.LogTopStrip("startup");
    }

    void Update()
    {
        if (_camera == null)
            _camera = GetComponent<Camera>();
        Mouse mouse = Mouse.current;
        if (_camera == null || mouse == null || !mouse.leftButton.wasPressedThisFrame)
            return;

        Vector2 pos = mouse.position.ReadValue();
        float vx = pos.x / Mathf.Max(1f, Screen.width);
        float vy = pos.y / Mathf.Max(1f, Screen.height);
        LogAtViewport(vx, vy, "click");
    }

    void LogTopStrip(string reason)
    {
        LogAtViewport(0.5f, 0.92f, reason);
        LogAtViewport(0.5f, 0.75f, reason + "-below-seam");
    }

    void LogAtViewport(float vx, float vy, string reason)
    {
        if (_camera == null)
            return;

        Debug.Log("[LoginStripProbe] ===== " + reason + " viewport=("
            + vx.ToString("F2") + "," + vy.ToString("F2") + ") =====");
        Debug.Log("[LoginStripProbe] camera=" + _camera.name
            + " clear=" + _camera.clearFlags
            + " bg=" + _camera.backgroundColor
            + " fov=" + _camera.fieldOfView
            + " near=" + _camera.nearClipPlane
            + " far=" + _camera.farClipPlane
            + " mask=" + _camera.cullingMask);
        Debug.Log("[LoginStripProbe] fog=" + RenderSettings.fog
            + " fogColor=" + RenderSettings.fogColor
            + " mode=" + RenderSettings.fogMode
            + " start=" + RenderSettings.fogStartDistance
            + " end=" + RenderSettings.fogEndDistance);

        L2HazeRing haze = L2HazeRing.Instance;
        if (haze == null)
            Debug.Log("[LoginStripProbe] L2HazeRing=null");
        else
            Debug.Log("[LoginStripProbe] L2HazeRing enabled=" + haze.enabled
                + " active=" + haze.gameObject.activeInHierarchy
                + " tint=" + L2HazeRing.CurrentTint);

        var heightFog = RenderingPacketServices.HeightFog;
        if (heightFog == null)
            Debug.Log("[LoginStripProbe] HeightFog=null");
        else
            Debug.Log("[LoginStripProbe] HeightFog intensity=" + heightFog.fogIntensity
                + " sphere=" + heightFog.renderFogSphere
                + " enabled=" + heightFog.isActiveAndEnabled);

        // Haze/clouds sit on culled layers — still list them if their AABB hits.
        Renderer[] allRends = Object.FindObjectsByType<Renderer>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        int overlay = 0;
        for (int i = 0; i < allRends.Length; i++)
        {
            Renderer r = allRends[i];
            if (r == null)
                continue;
            string layerName = LayerMask.LayerToName(r.gameObject.layer);
            if (layerName != "L2Haze" && layerName != "L2Clouds" && layerName != "L2Sky"
                && r.name.IndexOf("Haze", System.StringComparison.OrdinalIgnoreCase) < 0
                && r.name.IndexOf("WhiteRing", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (!RendererCoversViewport(r, vx, vy, out float minY, out float maxY, out float depth))
                continue;
            overlay++;
            Material mat = r.sharedMaterial;
            Debug.Log("[LoginStripProbe] Overlay cover #" + overlay + " name=" + r.name
                + " enabled=" + r.enabled
                + " active=" + r.gameObject.activeInHierarchy
                + " layer=" + layerName
                + " shader=" + (mat != null && mat.shader != null ? mat.shader.name : "null")
                + " mat=" + (mat != null ? mat.name : "null")
                + " vpY=[" + minY.ToString("F2") + ".." + maxY.ToString("F2") + "]"
                + " depth=" + depth.ToString("F1")
                + " path=" + PathOf(r.transform));
        }

        Ray ray = _camera.ViewportPointToRay(new Vector3(vx, vy, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, _camera.farClipPlane);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        if (hits.Length == 0)
            Debug.Log("[LoginStripProbe] Physics ray: nothing");
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            Debug.Log("[LoginStripProbe] Physics hit[" + i + "]=" + hit.collider.name
                + " dist=" + hit.distance.ToString("F2")
                + " layer=" + LayerMask.LayerToName(hit.collider.gameObject.layer)
                + " path=" + PathOf(hit.collider.transform));
        }

        int covered = 0;
        Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < rends.Length; i++)
        {
            Renderer r = rends[i];
            if (r == null || !r.enabled || !r.isVisible)
                continue;
            if (!RendererCoversViewport(r, vx, vy, out float minY, out float maxY, out float depth))
                continue;
            covered++;
            Material mat = r.sharedMaterial;
            Texture tex = null;
            if (mat != null)
            {
                if (mat.HasProperty("_BaseMap"))
                    tex = mat.GetTexture("_BaseMap");
                else if (mat.HasProperty("_MainTex"))
                    tex = mat.GetTexture("_MainTex");
            }
            Debug.Log("[LoginStripProbe] Renderer cover #" + covered + " name=" + r.name
                + " layer=" + LayerMask.LayerToName(r.gameObject.layer)
                + " shader=" + (mat != null && mat.shader != null ? mat.shader.name : "null")
                + " mat=" + (mat != null ? mat.name : "null")
                + " tex=" + (tex != null ? tex.name : "null")
                + " vpY=[" + minY.ToString("F2") + ".." + maxY.ToString("F2") + "]"
                + " depth=" + depth.ToString("F1")
                + " path=" + PathOf(r.transform));
        }

        if (covered == 0)
            Debug.LogError("[LoginStripProbe] no Renderer covers this viewport point — likely camera clear / post / UI");
    }

    bool RendererCoversViewport(Renderer r, float vx, float vy, out float minY, out float maxY, out float depth)
    {
        minY = 2f;
        maxY = -2f;
        depth = float.MaxValue;
        Bounds b = r.bounds;
        Vector3 c = b.center;
        Vector3 e = b.extents;
        bool any = false;
        float minX = 2f, maxX = -2f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);
            Vector3 v = _camera.WorldToViewportPoint(p);
            if (v.z <= 0f)
                continue;
            any = true;
            minX = Mathf.Min(minX, v.x);
            maxX = Mathf.Max(maxX, v.x);
            minY = Mathf.Min(minY, v.y);
            maxY = Mathf.Max(maxY, v.y);
            depth = Mathf.Min(depth, v.z);
        }
        if (!any)
            return false;
        // Expand a little — AABB in world ≠ tight screen rect.
        const float pad = 0.02f;
        return vx >= minX - pad && vx <= maxX + pad && vy >= minY - pad && vy <= maxY + pad;
    }

    static string PathOf(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
