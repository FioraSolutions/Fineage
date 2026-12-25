using UnityEngine;
using System.Collections.Generic;

public partial class MonsterAnimationAudioHandler : BaseAnimationAudioHandler
{
    [SerializeField] private string _monsterName;
    static readonly HashSet<string> LoggedUnknownDamageSound = new HashSet<string>();

    protected override void Initialize()
    {
        base.Initialize();
        ResolveMonsterName();

        MonsterEntity monster = GetComponent<MonsterEntity>();
        Npcgrp grp = monster != null && monster.NpcData != null ? monster.NpcData.Npcgrp : null;
        if (grp == null)
            return;

        NpcVoiceSource source = NpcVoiceSourceResolver.Resolve(grp);
        if (source.Kind == NpcVoiceSourceKind.MonSound && !string.IsNullOrEmpty(source.MonSoundNpcName))
        {
            if (string.IsNullOrEmpty(_monsterName))
                _monsterName = source.MonSoundNpcName;
        }
        else if (source.IsError)
        {
            int npcId = monster.Identity != null ? monster.Identity.Id : grp.NpcId;
            string key = npcId + "|" + (source.RawToken ?? "<missing>");
            if (LoggedUnknownDamageSound.Add(key))
            {
                FineageLog.Error(
                    FineageLogCategory.World,
                    "AudioService: monster id=" + npcId + " invalid npcgrp damage_sound"
                    + (source.MissingField ? " (missing field)" : " token=\"" + source.RawToken + "\""));
            }
        }
    }
}
