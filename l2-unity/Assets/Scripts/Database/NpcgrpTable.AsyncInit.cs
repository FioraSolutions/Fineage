using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class NpcgrpTable
{
    public IEnumerator InitializeAsync(NpcDecoEffectsTable decoEffects)
    {
        _decoEffects = decoEffects;
        if (_decoEffects != null)
            _decoEffects.Initialize();

        string dataPath = Path.Combine(Application.streamingAssetsPath, InterludeNpcgrpRelativePath);
        yield return BackgroundTableParseHost.RunSingleFile(
            dataPath,
            ParseNpcgrpsWithoutDeco,
            parsed =>
            {
                _npcgrps = parsed ?? new Dictionary<int, Npcgrp>();
                ApplySpawnTextureInference();
                ApplyDecoToNpcgrps();
                ApplyInterludePropertyLists();
            });
    }

    Dictionary<int, Npcgrp> ParseNpcgrpsWithoutDeco(string text)
    {
        var scratch = new NpcgrpTable
        {
            _npcgrps = new Dictionary<int, Npcgrp>(),
        };
        scratch.ReadNpcgrpsFromText(text, applyDeco: false);
        return scratch._npcgrps;
    }
}