using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>Reads placement structs from lossless world export property blobs.</summary>
public static class L2InterludeWorldExportGeometry
{
    public static bool TryReadVectorUu(L2InterludeWorldExport export, string property, out Vector3 vectorUu)
    {
        vectorUu = default;
        JObject prop = export?.Property(property);
        if (prop == null || !string.Equals((string)prop["struct"], "Vector", System.StringComparison.Ordinal))
            return false;
        if (prop["vector"] is not JObject vec)
            return false;
        vectorUu = new Vector3(
            (float?)vec["x"] ?? 0f,
            (float?)vec["y"] ?? 0f,
            (float?)vec["z"] ?? 0f);
        return true;
    }

    public static bool TryReadRotator(L2InterludeWorldExport export, string property, out L2UeRotatorInt rotator)
    {
        rotator = default;
        JObject prop = export?.Property(property);
        if (prop == null || !string.Equals((string)prop["struct"], "Rotator", System.StringComparison.Ordinal))
            return false;
        if (prop["rotator"] is not JObject rot)
            return false;
        rotator = new L2UeRotatorInt
        {
            Pitch = (int?)rot["pitch"] ?? 0,
            Yaw = (int?)rot["yaw"] ?? 0,
            Roll = (int?)rot["roll"] ?? 0,
        };
        return true;
    }

    public static bool TryReadL2RotatorTime(L2InterludeWorldExport export, string property, out L2RotatorTime time)
    {
        time = L2RotatorTime.DefaultOne;
        JObject prop = export?.Property(property);
        if (prop == null || !string.Equals((string)prop["struct"], "L2RotatorTime", System.StringComparison.Ordinal))
            return false;

        JToken sub = prop["subproperties"];
        if (sub is JArray outer && outer.Count > 0 && outer[0] is JArray inner)
        {
            for (int i = 0; i < inner.Count; i++)
            {
                if (inner[i] is not JObject field)
                    continue;
                string name = (string)field["name"];
                float value = (float?)field["value"] ?? 0f;
                if (name == "PitchTime")
                    time.PitchTime = value;
                else if (name == "YawTime")
                    time.YawTime = value;
                else if (name == "RollTime")
                    time.RollTime = value;
            }
            return true;
        }

        return false;
    }

    public static string ResolveStaticMeshRef(L2InterludeWorldPackage package, L2InterludeWorldExport export)
    {
        if (package == null || export == null)
            return null;
        if (!export.HasObjectProperty("StaticMesh"))
            return null;
        int index = export.ObjectReference("StaticMesh");
        if (index == 0)
            return null;
        return package.QualifiedObjectPath(index);
    }
}