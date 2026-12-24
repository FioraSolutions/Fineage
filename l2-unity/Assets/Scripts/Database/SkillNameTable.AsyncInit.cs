using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class SkillNameTable
{
    public IEnumerator InitializeAsync()
    {
        string classic = Path.Combine(Application.streamingAssetsPath, "Data/Meta/SkillName_Classic-eu.txt");
        string interlude = Path.Combine(Application.streamingAssetsPath, "Data/Meta/Skillname_interlude-e.txt");
        yield return BackgroundTableParseHost.Run(
            new[] { classic, interlude },
            ParsePayloads,
            ApplyParseState);
    }

    sealed class SkillNameParseState
    {
        public Dictionary<int, Dictionary<int, SkillNameData>> Names;
    }

    SkillNameParseState ParsePayloads(IReadOnlyList<string> texts)
    {
        var scratch = new SkillNameTable
        {
            _names = new Dictionary<int, Dictionary<int, SkillNameData>>(),
        };
        if (texts.Count > 0 && texts[0] != null)
            scratch.ReadActionsFromText(texts[0]);
        if (texts.Count > 1 && texts[1] != null)
            scratch.ReadNameInterludeFromText(texts[1]);
        return new SkillNameParseState { Names = scratch._names };
    }

    void ApplyParseState(SkillNameParseState state)
    {
        _names = state?.Names ?? new Dictionary<int, Dictionary<int, SkillNameData>>();
    }
}