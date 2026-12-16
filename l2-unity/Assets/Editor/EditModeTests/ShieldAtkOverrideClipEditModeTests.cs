using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2289: the skillgrp gesture Y = ShieldAtk is stored by retail only with its 1HS suffix (shieldatk_1HS_&lt;body&gt;,
/// InterludeAnimResourceTake.tsv; Resources ao_ShieldAtk_1HS_&lt;body&gt;). The shared override lookup
/// (SkillAnimationDatabase.GetOverrideClip, used by the plan timing SkillPlanTimingResolver and by CastClipPlayable)
/// looked only for the bare ao_ShieldAtk_&lt;body&gt; and threw "override clip missing". Every player body must resolve
/// ShieldAtk to the retail ShieldAtk_1HS clip, and a bare-take slot (PicItem) must keep resolving to its bare clip.
/// </summary>
public sealed class ShieldAtkOverrideClipEditModeTests
{
    [OneTimeSetUp]
    public void LoadCatalogs()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [Test]
    public void ShieldAtk_resolves_to_the_retail_ShieldAtk_1HS_take_on_every_player_body()
    {
        string[] bodies = SkillAnimationDatabase.AllRaceTokensForCatalog().ToArray();
        Assert.IsNotEmpty(bodies, "race clip catalog has no player bodies");
        foreach (string body in bodies)
        {
            AnimationClip clip = SkillAnimationDatabase.GetOverrideClip("ShieldAtk", body);
            Assert.IsNotNull(clip, "ShieldAtk on " + body);
            StringAssert.Contains("ao_ShieldAtk_1HS_" + body, clip.name,
                "ShieldAtk on " + body + " must be the retail shieldatk_1HS take, got " + clip.name);
            Assert.Greater(clip.length, 0f, "ShieldAtk clip length on " + body);
        }
    }

    [Test]
    public void Shield_skills_plan_their_ShieldAtk_phase_with_a_real_clip_on_every_player_body()
    {
        EditModeSkillgrp.Bind();
        int index = 0;
        foreach (string body in SkillAnimationDatabase.AllRaceTokensForCatalog())
        {
            using (var real = new SkillPlanRealTiming(900389 + index, body, "1HS"))
            {
                List<int> shieldSkills = ShieldAtkSkills();
                Assert.IsNotEmpty(shieldSkills, "no player-tree skill has the ShieldAtk combo entry");
                foreach (int skillId in shieldSkills)
                {
                    MagicSkillUseDto use = real.Use(skillId, 4000, 4000, real.ObjectId, 1);
                    if (use.Kind != MagicSkillUseKind.Cast)
                        continue;
                    AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
                    SkillExecutionPlan plan = real.Build(
                        use, SkillExecutionPlanResolver.PlayerCastKindOf(use), combo.GetAnimCycle(),
                        () => real.Manager.BodyProfileOf(real.ObjectId));
                    Assert.IsNotEmpty(plan.Phases, "skill " + skillId + " on " + body + " has no phase");
                    for (int i = 0; i < plan.Phases.Count; i++)
                        Assert.Greater(plan.Timing.ClipDurations[i], 0f,
                            "skill " + skillId + " on " + body + " phase " + i + " '" + plan.Phases[i].Clip + "' has no clip");
                }
            }
            index++;
        }
    }

    /// <summary>Player-tree skills (docs/interlude-ref/skills/player-skill-trees.json) whose skillgrp combo plays ShieldAtk.</summary>
    static List<int> ShieldAtkSkills()
    {
        string path = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "docs", "interlude-ref", "skills", "player-skill-trees.json"));
        if (!File.Exists(path))
            throw new FileNotFoundException("no class skill trees at " + path, path);
        var ids = new SortedSet<int>();
        foreach (Match m in Regex.Matches(File.ReadAllText(path), "\"skillId\"\\s*:\\s*(\\d+)"))
            ids.Add(int.Parse(m.Groups[1].Value));
        var result = new List<int>();
        foreach (int id in ids)
        {
            Skillgrp grp = SkillgrpTable.Instance.GetSkill(id, 1);
            if (grp == null)
                throw new InvalidOperationException("skill " + id + " lv=1 has no skillgrp row (Data/Meta/Skillgrp_Interlude.txt)");
            if (SkillExecutionPlanResolver.IsNoBodyAnimation(grp.Animation))
                continue;
            AnimationCombo combo = TablePacketServices.SkillGrps.GetAnimComboBySkillId(id, 1);
            if (combo == null)
                throw new InvalidOperationException("skill " + id + " lv=1 animation=[" + grp.Animation + "] has no AnimationCombo row");
            if (combo.GetAnimCycle().Any(e => string.Equals(e != null ? e.Trim() : null, "ShieldAtk", StringComparison.OrdinalIgnoreCase)))
                result.Add(id);
        }
        return result;
    }

    [Test]
    public void PicItem_bare_take_still_resolves_to_its_bare_clip()
    {
        foreach (string body in SkillAnimationDatabase.AllRaceTokensForCatalog())
        {
            AnimationClip clip = SkillAnimationDatabase.GetOverrideClip("PicItem", body);
            Assert.IsNotNull(clip, "PicItem on " + body);
            StringAssert.Contains("ao_PicItem_" + body, clip.name, "PicItem on " + body);
        }
    }
}
