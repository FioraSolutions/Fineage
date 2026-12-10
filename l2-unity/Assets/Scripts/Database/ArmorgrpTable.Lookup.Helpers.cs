using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class ArmorgrpTable
{
    static void ApplyRaceMeshTextures(Armorgrp armorgrp, CharacterRaceAnimation race, string value)
    {
        List<List<string>> multi = DatUtils.ParseMultiArray(value);
        if (multi == null || multi.Count < 2)
            return;

        List<string> models = multi[0];
        List<string> textures = multi[1];
        ApplyRaceMeshTextureLists(armorgrp, race, models, textures);
    }

    /// <summary>
    /// Stores one race's model/texture slots from the Interlude columns. <c>AllModels</c> keeps the
    /// raw "None" holes (a one-piece robe's legs slot), <c>FirstModel</c>/<c>FirstTexture</c>
    /// skip them.
    /// </summary>
    static void ApplyRaceMeshTextureLists(Armorgrp armorgrp, CharacterRaceAnimation race,
        List<string> models, List<string> textures)
    {
        byte raceIndex = (byte)race;
        armorgrp.AllModels[raceIndex] = models;
        armorgrp.AllTextures[raceIndex] = textures;

        armorgrp.FirstModel[raceIndex] = FirstNonNone(models);
        armorgrp.FirstTexture[raceIndex] = FirstNonNone(textures);
    }

    static string FirstNonNone(List<string> values)
    {
        if (values == null)
            return null;
        for (int i = 0; i < values.Count; i++)
        {
            string v = values[i];
            if (!string.IsNullOrEmpty(v) &&
                !string.Equals(v, "None", StringComparison.OrdinalIgnoreCase))
                return v;
        }
        return values.Count > 0 ? values[0] : null;
    }
}
