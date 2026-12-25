using FMOD;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using Debug = UnityEngine.Debug;

public partial class SkillgrpTable
{
    public void Initialize()
    {
        TablePacketServices.Bind(skillGrps: this);
        _skills = new Dictionary<int, Dictionary<int, Skillgrp>>();
        _animationsCombo = new Dictionary<string, AnimationCombo>();
        // Official Interlude skillgrp is the only source of skill rows, animation tags and
        // visual effects. Skillgrp_Classic only supplements columns Interlude skillgrp.dat
        // does not carry (cool_time, reuse_delay, effect_point, icon panel, enchant icon, ...)
        // for skill rows that already exist in Interlude; it never adds skills and never
        // provides animation or visual effect data.
        ReadActions(Path.Combine(Application.streamingAssetsPath, "Data/Meta/Skillgrp_Interlude.txt"), SkillgrpRowSource.InterludeBase);
        ReadActions(Path.Combine(Application.streamingAssetsPath, "Data/Meta/Skillgrp_Classic.txt"), SkillgrpRowSource.SupplementNonVisualColumns);
        ReadAnimationCombo_Interlude();
    }

    private enum SkillgrpRowSource
    {
        InterludeBase,
        SupplementNonVisualColumns,
    }

    private void ReadActions(string dataPath, SkillgrpRowSource source)
    {
        if (!File.Exists(dataPath))
            throw new FileNotFoundException("[SkillgrpTable] skillgrp table not found: " + dataPath, dataPath);
        ReadActionsFromText(File.ReadAllText(dataPath), source);
    }

    private void ReadActionsFromText(string text, SkillgrpRowSource source)
    {
        if (string.IsNullOrEmpty(text))
            return;

        using (StringReader reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                Skillgrp skillGrp = new Skillgrp();

                string[] keyvals = line.Split('\t');

                for (int i = 0; i < keyvals.Length; i++)
                {
                    if (!keyvals[i].Contains("="))
                    {
                        continue;
                    }

                    string[] keyval = keyvals[i].Split("=");
                    string key = keyval[0];
                    string value = keyval[1];

                    switch (key)
                    {
                        case "skill_id":
                            skillGrp.Id = int.Parse(value);
                            break;
                        case "skill_level":
                            skillGrp.Level = int.Parse(value);
                            break;
                        case "skill_sublevel":
                            skillGrp.SubLevel = int.Parse(value);
                            break;
                        case "icon_type":
                            skillGrp.Icon_type = int.Parse(value);
                            break;
                        case "MagicType":
                            skillGrp.MagicType = int.Parse(value);
                            break;
                        case "operate_type":
                            skillGrp.OperateType = int.Parse(value);
                            break;
                        case "mp_consume":
                            skillGrp.MpConsume = int.Parse(value);
                            break;
                        case "cast_range":
                            skillGrp.CastRange = int.Parse(value);
                            break;
                        case "cast_style":
                            skillGrp.CastStyle = int.Parse(value);
                            break;
                        case "hit_time":
                           // float.Parse(settings.data, CultureInfo.InvariantCulture);
                            skillGrp.HitTime = double.Parse(value, CultureInfo.InvariantCulture);
                            break;
                        case "cool_time":
                            skillGrp.CoolTime = double.Parse(value, CultureInfo.InvariantCulture);
                            break;
                        case "reuse_delay":
                            skillGrp.ReuseDelay = double.Parse(value, CultureInfo.InvariantCulture);
                            break;
                        case "effect_point":
                            skillGrp.EffectPoint = int.Parse(value);
                            break;
                        case "is_magic":
                            skillGrp.IsMagic = int.Parse(value);
                            break;
                        case "origin_skill":
                            skillGrp.IsDouble = int.Parse(value);
                            break;
                        case "animation":
                            string animation = DatUtils.CleanupString(value);
                            skillGrp.Animation = NormalizeToken(DatUtils.CleanupStringNew(animation));
                            break;
                        case "skill_visual_effect":
                            skillGrp.SkillVisualEffect = DatUtils.CleanupString(value);
                            break;
                        case "icon":
                            skillGrp.Icon = DatUtils.CleanupString(value);
                            break;
                        case "icon_panel":
                            skillGrp.IconPanel = DatUtils.CleanupString(value);
                            break;
                        case "debuff":
                            skillGrp.Debuff = int.Parse(value);
                            break;
                        case "resist_cast":
                            skillGrp.ResistCast = int.Parse(value);
                            break;
                        case "enchant_skill_level":
                            skillGrp.EnchantSkillLevel = int.Parse(value);
                            break;
                        case "enchant_icon":
                            skillGrp.EnchantIcon = DatUtils.CleanupString(value);
                            break;
                        case "hp_consume":
                            skillGrp.HpConsume = int.Parse(value);
                            break;
                        case "rumble_self":
                            skillGrp.RumbleSelf = int.Parse(value);
                            break;
                        case "rumble_target":
                            skillGrp.RumbleTarget = int.Parse(value);
                            break;
                    }
                }
                if (source == SkillgrpRowSource.InterludeBase)
                    TryAdd(skillGrp);
                else
                    SupplementNonVisualColumns(skillGrp);
            }
            
            // Debug.Log($"Successfully imported {_skills.Count} skills(s) from {dataPath}");
        }

    }
}
