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
        string classic = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Skillgrp_Classic.txt");
        string combo = Path.Combine(Application.streamingAssetsPath, "Data/Meta/AnimationCombo_Interlude.txt");
        yield return BackgroundTableParseHost.Run(
            new[] { interlude, classic, combo },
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
        string classic = texts.Count > 1 ? texts[1] : null;
        string combo = texts.Count > 2 ? texts[2] : null;

        if (interlude == null)
            throw new FileNotFoundException("[SkillgrpTable] skillgrp table not found");
        scratch.ReadActionsFromText(interlude, SkillgrpRowSource.InterludeBase);
        if (classic != null)
            scratch.ReadActionsFromText(classic, SkillgrpRowSource.SupplementNonVisualColumns);
        if (combo != null)
            scratch.ReadAnimationComboFromText(combo);
        else
            throw new FileNotFoundException("[SkillgrpTable] animation combo table not found");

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