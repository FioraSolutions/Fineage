using UnityEngine;

public class NpcAnimationAudioHandler : CharacterAnimationAudioHandler
{
    protected override void Initialize()
    {
        base.Initialize();

        NpcEntity npc = GetComponent<NpcEntity>();
        Npcgrp grp = npc != null && npc.NpcData != null ? npc.NpcData.Npcgrp : null;
        if (grp == null)
        {
            TryBindChrSoundBankFromEntity();
            return;
        }

        NpcVoiceSource source = NpcVoiceSourceResolver.Resolve(grp);
        switch (source.Kind)
        {
            case NpcVoiceSourceKind.ChrSound:
                _chrSoundBank = source.ChrSoundBank;
                break;
            case NpcVoiceSourceKind.MonSound:
            case NpcVoiceSourceKind.None:
                // Valid Interlude npcgrp data: peaceful NPCs on monster meshes use MonSound*.*
                // (e.g. Nerupa 30370, Fairy 31848, Treant 31851) and chests/statues/silent NPCs
                // have an empty damage_sound={}.
                break;
            default:
                int npcId = npc.Identity != null ? npc.Identity.Id : grp.NpcId;
                LogMissingChrSoundOnce(npcId, source.MissingField ? "damage_sound" : "damage_sound(" + source.RawToken + ")");
                break;
        }
    }
}
