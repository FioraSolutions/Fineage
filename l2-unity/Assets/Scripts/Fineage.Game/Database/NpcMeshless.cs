using System;

/// <summary>
/// An npcgrp row without a skeletal mesh (<c>mesh_name=[None]</c>, or the <c>[-1]</c> sentinel). In the original client
/// these are not bodies: Gatekeeper Ziggurat/Spirit, Teleportation Cubic, Soul Collector are classes in
/// <c>lineagenpc.u</c> whose visual comes from the class defaults (DrawType, emitters), not from an animations
/// package. The importer has nothing to build from, and the class defaults are not extracted into the repo, so
/// such a row is reported by name instead of falling into the "mesh 'None' has no prefab" import error.
/// </summary>
public static class NpcMeshless
{
    public const string DumpCommand =
        "EXPORT_OUT=/tmp/lineagenpc-dump tools/interlude-extract/export_client_packages.sh -- LineageNPC LineageNPC2 LineageEffect";

    public static bool IsMeshless(string mesh)
    {
        if (string.IsNullOrWhiteSpace(mesh))
            return true;
        return string.Equals(mesh, "None", StringComparison.OrdinalIgnoreCase)
            || string.Equals(mesh, "-1", StringComparison.Ordinal);
    }

    public static string FormatError(string className, string mesh) =>
        "npcgrp row has no mesh (mesh_name=[" + (mesh ?? "") + "]); its visual is the class defaults of '"
        + (string.IsNullOrEmpty(className) ? "(no class_name)" : className)
        + "' (DrawType/emitters in lineagenpc.u), which are not extracted into the repo. Dump them with "
        + DumpCommand;
}
