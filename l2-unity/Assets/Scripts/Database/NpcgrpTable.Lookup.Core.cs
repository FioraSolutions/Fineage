using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class NpcgrpTable
{
    private void ReadNpcgrps() {
        _npcgrps = new Dictionary<int, Npcgrp>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeNpcgrpRelativePath);
        if (!File.Exists(dataPath)) {
            Debug.LogError("NpcgrpTable: missing Interlude npcgrp table path=\"" + dataPath + "\"");
            return;
        }

        ReadNpcgrpsFromText(File.ReadAllText(dataPath), applyDeco: true);
        ApplySpawnTextureInference();
        ApplyInterludePropertyLists();
    }

    void ReadNpcgrpsFromText(string text, bool applyDeco)
    {
        if (string.IsNullOrEmpty(text))
            return;

        using (StringReader reader = new StringReader(text)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                Npcgrp npcgrp = new Npcgrp();

                string[] keyvals = line.Split('\t');

                for (int i = 0; i < keyvals.Length; i++) {
                    if (!keyvals[i].Contains("=")) {
                        continue;
                    }

                    string[] keyval = keyvals[i].Split("=");
                    string key = keyval[0];
                    string value = keyval[1];

                    switch (key) {
                        case "npc_id": 
                            npcgrp.NpcId = int.Parse(value); 
                            break;
                        case "class_name": //[LineageNPC.e_warehouse_keeper_FDwarf]	
                            npcgrp.ClassName = DatUtils.CleanupString(value);
                            break;
                        case "mesh_name": //[LineageNPCs.e_warehouse_keeper_FDwarf_m00]	
                            npcgrp.Mesh = DatUtils.CleanupString(value);
                            break;
                        case "texture_name": //{[LineageNPCsTex.e_warehouse_keeper_FDwarf_m00_t00_b00];[LineageNPCsTex.e_warehouse_keeper_FDwarf_m00_t00_b01];...}
                            var allMaterials = DatUtils.ParseMultiArray(value);
                            npcgrp.Materials = allMaterials[0].ToArray();
                            break;
                        case "attack_sound1": //{[ItemSound.fist_1];[ItemSound.fist_2];[ItemSound.fist_3]}	
                            npcgrp.AttackSounds = DatUtils.ParseArray(value);
                            break;
                        case "defense_sound1": //{[ItemSound.armor_underwear_1];[ItemSound.armor_underwear_2];[ItemSound.armor_underwear_3];[ItemSound.armor_underwear_4];[ItemSound.armor_leather_7]}
                            npcgrp.DefenseSounds = DatUtils.ParseArray(value);
                            break;
                        case "damage_sound": //{[ChrSound.FNpc_Young_Dmg_1];[ChrSound.FNpc_Young_Dmg_2];[ChrSound.FNpc_Young_Dmg_3]}
                            npcgrp.DamageSounds = DatUtils.ParseArray(value);
                            break;
                        case "attack_effect": //[LineageEffect.p_u002_a]
                            npcgrp.AttackEffect = DatUtils.CleanupString(value);
                            break;
                        case "npc_speed": //{[LineageNPCsTex.e_warehouse_keeper_FDwarf_m00_t00_b00];[LineageNPCsTex.e_warehouse_keeper_FDwarf_m00_t00_b01];...}
                            npcgrp.Speed = float.Parse(value, CultureInfo.InvariantCulture.NumberFormat) / L2WorldUnits.UuPerMeter;
                            break;
                        case "collision_height":
                            npcgrp.CollisionHeight = float.Parse(value, CultureInfo.InvariantCulture.NumberFormat) / L2WorldUnits.UuPerMeter;
                            break;
                        case "collision_radius":
                            npcgrp.CollisionRadius = float.Parse(value, CultureInfo.InvariantCulture.NumberFormat) / L2WorldUnits.UuPerMeter;
                            break;
                        case "social":
                            npcgrp.Friendly = (value == "1");
                            break;
                        case "hpshowable":
                            npcgrp.HpVisible = (value == "1");
                            break;
                        case "slot_rhand":
                            npcgrp.Rhand = int.Parse(value);
                            break;
                        case "slot_lhand":
                            npcgrp.Lhand = int.Parse(value);
                            break;
                        case "org_hp":
                           // npcgrp.MaxHp = float.Parse(value, CultureInfo.InvariantCulture.NumberFormat);
                           npcgrp.MaxHp = float.Parse(value, CultureInfo.InvariantCulture.NumberFormat);
                            break;
                        case "org_mp":
                            npcgrp.MaxMp = float.Parse(value, CultureInfo.InvariantCulture.NumberFormat);
                            break;
                        case "npc_type":
                            string type = DatUtils.CleanupString(value);
                            npcgrp.Type = type;
                            break;
                        case "sound_random":
                            npcgrp.SoundRandomPercent = int.Parse(value);
                            break;
                        case "property_list":
                            ParsePropertyList(npcgrp, value);
                            break;
                    }
                }

                if (applyDeco && _decoEffects != null && _decoEffects.TryGet(npcgrp.NpcId, out NpcDecoEffect deco))
                    npcgrp.Deco = deco;

                _npcgrps.TryAdd(npcgrp.NpcId, npcgrp);
            }

            // Debug.Log($"Successfully imported {_npcgrps.Count} npcgrp(s)");
        }
    }

    void ApplyDecoToNpcgrps()
    {
        if (_npcgrps == null || _decoEffects == null)
            return;
        foreach (KeyValuePair<int, Npcgrp> pair in _npcgrps)
        {
            if (_decoEffects.TryGet(pair.Key, out NpcDecoEffect deco))
                pair.Value.Deco = deco;
        }
    }
}
