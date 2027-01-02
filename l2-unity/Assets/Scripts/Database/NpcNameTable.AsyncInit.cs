using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class NpcNameTable
{
    public IEnumerator InitializeAsync()
    {
        _loggedMissingIds.Clear();
        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeNpcNameRelativePath);
        yield return BackgroundTableParseHost.RunSingleFile(
            dataPath,
            text => LocalizedMetaTableMerge.ParseNpcNamesWithLocale(InterludeNpcNameRelativePath, text),
            parsed => _npcNames = parsed ?? new Dictionary<int, NpcName>());
    }
}