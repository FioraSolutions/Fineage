using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class SkillgrpTable
{
    sealed class SkillgrpParseState
    {
        public Dictionary<int, Dictionary<int, Skillgrp>> Skills;
        public Dictionary<string, AnimationCombo> Combos;
    }

    public IEnumerator InitializeAsync()
    {
        TablePacketServices.Bind(skillGrps: this);
        string interlude = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Skillgrp_Interlude.txt");
        string supplement = Path.Combine(Application.streamingAssetsPath, InterludeSkillgrpSupplementRelativePath);
        string combo = Path.Combine(Application.streamingAssetsPath, "Data/Meta/AnimationCombo_Interlude.txt");
        if (!File.Exists(interlude))
            throw new FileNotFoundException("[SkillgrpTable] skillgrp table not found: " + interlude, interlude);
        if (!File.Exists(supplement))
            throw new FileNotFoundException("[SkillgrpTable] skillgrp supplement not found: " + supplement, supplement);
        if (!File.Exists(combo))
            throw new FileNotFoundException("[SkillgrpTable] animation combo table not found: " + combo, combo);
        yield return BackgroundTableParseHost.Run(
            new[] { interlude, supplement, combo },
            ParsePayloads,
            ApplyParseState);
    }

    static SkillgrpParseState ParsePayloads(IReadOnlyList<string> texts)
    {
        var scratch = new SkillgrpTable
        {
            _skills = new Dictionary<int, Dictionary<int, Skillgrp>>(),
            _animationsCombo = new Dictionary<string, AnimationCombo>(),
        };

        string interlude = texts.Count > 0 ? texts[0] : null;
        string supplement = texts.Count > 1 ? texts[1] : null;
        string combo = texts.Count > 2 ? texts[2] : null;

        if (interlude == null)
            throw new FileNotFoundException("[SkillgrpTable] skillgrp table not found: Skillgrp_Interlude.txt");
        scratch.ReadActionsFromText(interlude, SkillgrpRowSource.InterludeBase);
        if (supplement == null)
            throw new FileNotFoundException("[SkillgrpTable] skillgrp supplement not found: Skillgrp_Supplement.txt");
        scratch.ReadActionsFromText(supplement, SkillgrpRowSource.SupplementNonVisualColumns);
        if (combo == null)
            throw new FileNotFoundException("[SkillgrpTable] animation combo table not found: AnimationCombo_Interlude.txt");
        scratch.ReadAnimationComboFromText(combo);

        return new SkillgrpParseState
        {
            Skills = scratch._skills,
            Combos = scratch._animationsCombo,
        };
    }

    void ApplyParseState(SkillgrpParseState state)
    {
        _skills = state?.Skills ?? new Dictionary<int, Dictionary<int, Skillgrp>>();
        _animationsCombo = state?.Combos ?? new Dictionary<string, AnimationCombo>();
    }
}