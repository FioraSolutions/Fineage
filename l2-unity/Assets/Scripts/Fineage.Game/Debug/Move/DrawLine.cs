using System.Collections.Generic;
using UnityEngine;

public class DrawLine : MonoBehaviour
{
    const string DebugMoveLineMaterialPath = "Assets/Resources/Data/Debug/Materials/DebugMoveLine.mat";

    LineRenderer lineRenderer;
    readonly List<LineModel> lineRenderers = new List<LineModel>();

    void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        if (lineRenderer != null)
            lineRenderer.enabled = false;
    }

    public void DrawNewLineV2(int entity_id, Vector3 point1, Vector3 point2, Color color)
    {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        return;
#endif
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        if (lineRenderer == null)
        {
            Debug.LogError("[DrawLine] Missing LineRenderer on DebugMove host; cannot draw movement debug line.");
            return;
        }

        if (lineRenderer.sharedMaterial == null)
        {
            Debug.LogError("[DrawLine] World/Effects/DebugLine LineRenderer has no sharedMaterial; assign "
                + DebugMoveLineMaterialPath + ".");
            return;
        }

        LineRenderer newLine = Instantiate(lineRenderer, transform, worldPositionStays: true);
        newLine.enabled = true;
        newLine.positionCount = 2;
        newLine.startColor = color;
        newLine.endColor = color;
        newLine.startWidth = 0.01f;
        newLine.endWidth = 0.01f;
        newLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        newLine.receiveShadows = false;
        newLine.SetPosition(0, point1);
        newLine.SetPosition(1, point2);

        lineRenderers.Add(new LineModel(entity_id, newLine, point1, point2));
    }

    public void RemoveDebugLines(int entity_id)
    {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        return;
#endif
        for (int i = lineRenderers.Count - 1; i >= 0; i--)
        {
            LineModel model = lineRenderers[i];
            if (model.GetEntityId() != entity_id)
                continue;

            LineRenderer render = model.GetLineRender();
            if (render != null)
                DestroyLineObject(render.gameObject);

            lineRenderers.RemoveAt(i);
        }
    }

    static void DestroyLineObject(GameObject lineObject)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Object.DestroyImmediate(lineObject);
            return;
        }
#endif
        Object.Destroy(lineObject);
    }

    public class LineModel
    {
        readonly LineRenderer render;
        readonly Vector3 point1;
        readonly Vector3 point2;
        readonly int entity_id;

        public LineModel(int entity_id, LineRenderer render, Vector3 point1, Vector3 point2)
        {
            this.render = render;
            this.point1 = point1;
            this.point2 = point2;
            this.entity_id = entity_id;
        }

        public int GetEntityId() => entity_id;

        public LineRenderer GetLineRender() => render;

        public override bool Equals(object obj)
        {
            if (obj is LineModel other)
                return entity_id == other.entity_id;
            return false;
        }

        public override int GetHashCode() => entity_id.GetHashCode();
    }
}