using System;
using NUnit.Framework;

/// <summary>
/// Minimal in-memory <see cref="SkillVisualCatalog"/> rows for #3095 B12: invented effect keys, not retail skills like 4548.
/// </summary>
public static class EditModeSyntheticSkillVisual
{
    public const int InventedMissingSkillId = 9893094;
    public const string InventedMissingEffect = "editmode_3095_nonexistent_effect_ta";

    public const int SpawnOnTargetSkillId = 9893095;
    public const string SpawnOnTargetEffect = "el_wind_strike_ta";

    const string PlacementHeader =
        "class\tflying_time\tphase\teffect_class\tattach_on\tattach_bone_name\tb_spawn_on_target\t" +
        "b_on_multi_target\tb_relative_to_cylinder\toffset_x\toffset_y\toffset_z\tscale_size\tspawn_delay\tb_absolute\teffect_super\n";

    const string VisualTableHeader =
        "skill_id\tbinding\tvisual_key\th5_effects\tsource\n";

    public static SkillVisualResolution ResolveInventedMissingCatalog(int level, System.Func<string, bool> hasAsset)
    {
        SkillVisualCatalog catalog = BuildInventedMissingCatalog(out string error);
        Assert.IsNotNull(catalog, error);
        SkillVisualResolution resolution = catalog.Resolve(InventedMissingSkillId, level, hasAsset);
        Assert.AreEqual(SkillVisualStatus.Missing, resolution.Status, "synthetic skill must report missing invented effect");
        return resolution;
    }

    public static SkillVisualResolution ResolveSpawnOnTargetCatalog(int level, System.Func<string, bool> hasAsset)
    {
        SkillVisualCatalog catalog = BuildSpawnOnTargetCatalog(out string error);
        Assert.IsNotNull(catalog, error);
        SkillVisualResolution resolution = catalog.Resolve(SpawnOnTargetSkillId, level, hasAsset);
        Assert.AreEqual(SkillVisualStatus.Ready, resolution.Status, "precondition: synthetic on-target part is catalog-ready");
        return resolution;
    }

    public static string ExpectedMissingTargetLog(SkillVisualResolution resolution, string partKey, string phase, int targetObjectId)
    {
        return "[SkillVisual] skill=" + resolution.SkillId +
               " level=" + resolution.Level +
               " part=" + partKey +
               " phase=" + phase +
               " field=spawn_on_target: target entity missing objectId=" + targetObjectId;
    }

    static SkillVisualCatalog BuildInventedMissingCatalog(out string error)
    {
        string desc =
            "skill_id\tlevel\tdesc\n" +
            InventedMissingSkillId + "\t1\tskill.synthetic.3095.missing\n";
        string usk =
            "skill_id\tclass\tflying\tphase\teffect\n" +
            InventedMissingSkillId + "\tskill.synthetic.3095.missing\t0\tshot\t" + InventedMissingEffect + "\n";
        string table = VisualTableHeader +
                       InventedMissingSkillId + "\tvisual\tskill.synthetic.3095.missing\t" + InventedMissingEffect + "\tEditMode\n";
        string placement = PlacementHeader +
                           "skill.synthetic.3095.missing\t\tshot\t" + InventedMissingEffect +
                           "\t0\t0\t0\t\t\t\t\t\t\t\t\tEmitter\n";

        if (!SkillVisualCatalog.TryParse(desc, usk, table, placement, out SkillVisualCatalog catalog, out error))
            return null;
        return catalog;
    }

    static SkillVisualCatalog BuildSpawnOnTargetCatalog(out string error)
    {
        string desc =
            "skill_id\tlevel\tdesc\n" +
            SpawnOnTargetSkillId + "\t1\tskill.synthetic.3095.on_target\n";
        string usk =
            "skill_id\tclass\tflying\tphase\teffect\n" +
            SpawnOnTargetSkillId + "\tskill.synthetic.3095.on_target\t0\texplosion\t" + SpawnOnTargetEffect + "\n";
        string table = VisualTableHeader +
                       SpawnOnTargetSkillId + "\tvisual\tskill.synthetic.3095.on_target\t" + SpawnOnTargetEffect + "\tEditMode\n";
        string placement = PlacementHeader +
                           "skill.synthetic.3095.on_target\t\texplosion\t" + SpawnOnTargetEffect +
                           "\t0\t0\t1\t\t\t\t\t\t\t\t\tEmitter\n";

        if (!SkillVisualCatalog.TryParse(desc, usk, table, placement, out SkillVisualCatalog catalog, out error))
            return null;
        return catalog;
    }
}