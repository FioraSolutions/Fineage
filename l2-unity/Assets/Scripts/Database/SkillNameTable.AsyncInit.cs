using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class SkillNameTable
{
    public IEnumerator InitializeAsync()
    {
        _loggedMissingKeys.Clear();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeSkillNameRelativePath);
        yield return BackgroundTableParseHost.RunSingleFile(
            dataPath,
            text => LocalizedMetaTableMerge.ParseSkillNamesWithLocale(InterludeSkillNameRelativePath, text),
            parsed => _names = parsed ?? new Dictionary<int, Dictionary<int, SkillNameData>>());
    }
}