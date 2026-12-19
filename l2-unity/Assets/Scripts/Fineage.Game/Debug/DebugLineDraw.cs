using UnityEngine;

public class DebugLineDraw 
{
    static bool TryGetDrawLine(out DrawLine line)
    {
        line = null;
        GameObject debugObject = GameObject.FindWithTag("DebugMove");
        if (debugObject == null)
            return false;
        line = debugObject.GetComponent<DrawLine>();
        return line != null;
    }

    public static void ShowDrawLineDebug(int objId, Vector3 source, Vector3 targetObj, Color color)
    {
        if (!TryGetDrawLine(out DrawLine _))
            return;

        //var vector1 = new Vector3(transform.x, transform.y, transform.z);
        //var vector2 = new Vector3(targetObj.x, transform.y, targetObj.z);
       // _debugLine.DrawNewLineV2(objId, source, targetObj, color);
    }

    public static void ShowDrawLineDebugNpc(int objId, Vector3 source, Vector3 targetObj, Color color)
    {
        if (!TryGetDrawLine(out DrawLine debugLine))
            return;

        debugLine.DrawNewLineV2(objId, source, targetObj, color);
    }

    public static void RemoveDrawLineDebug(int objId)
    {
        if (!TryGetDrawLine(out DrawLine _))
            return;

        //var vector1 = new Vector3(transform.x, transform.y, transform.z);
        //var vector2 = new Vector3(targetObj.x, transform.y, targetObj.z);
        //_debugLine.RemoveDebugLines(objId);
    }
}