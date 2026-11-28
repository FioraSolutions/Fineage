# Combat event pipeline (client)

One path from the zone's combat packets to sound and reaction. AnimNotifies only say *when* inside a clip.

## Before (until #1912)

```mermaid
flowchart TD
  A[Attack packet] --> H[HitManager.TryPresentMelee...]
  H --> C[CombatAudioHitContext.Set - static channel]
  H --> R[Entity.PlayHitReaction]
  R --> O3[Entity.OnHit crit,shield,attacker -> PlayHitImpact]
  R -. never reached .-> O1[MonsterEntity / PlayerEntity / UserEntity / NpcEntity OnHit bool -> Dmg voice]
  S[StatusUpdate HP drop] --> R2[PlayHitReaction again, no attacker -> armor_underwear_1 fallback]
  A --> N[Animator state: PlayerStateAtk / UserStateAtk / NpcStateAtk / MonsterStateAtk]
  N --> P1[PlaySoundAtRatio Atk, Swish, weapon item sounds - magic ratios 0 / 0.25]
  A --> W[CombatSwingAudio local swing]
  AN[AnimNotifyPlayback] --> P2[AnimNotify_Sound waves]
  AN -. AttackVoice: 'no pawn voice binding' error .-> X[silent]
  D[Die packet] --> PD[EntityActionVisual.PlayDeath]
  PD --> P3[Monster Death FMOD + PlayUserDeathSound]
  PD --> N2[NpcStateDeath / UserStateDead PlaySoundAtRatio Death]
  P1 & W & O3 --> T[PlayClipAtWorld Combat, NO radius -> missing-radius refused, returns true]
```

## After

```mermaid
flowchart TD
  A[Attack packet] --> SP[HitManager.SchedulePacketHits]
  SP --> PA[Pipeline.OnAttackPacket: swing serial, soulshot, books damage per target]
  HT[row hit time] --> PH[Pipeline.OnHit: once per swing+row]
  ST[StatusUpdate HP drop] --> PD2[Pipeline.OnHpDrop: only damage no Attack explains = DoT]
  PD2 --> PH
  D[Die packet] --> DE[Pipeline.OnDeath: once per life]
  RV[Entity.SetDead false] --> SA[Pipeline.SyncAlive: revive]
  CL[AnimNotifyPlayback: clip timing, cycle serial, observes the blended-in state] --> CN[Pipeline.OnClipNotify swing cues / AllowClipSound death-once, rebirth-once]
  PA & PH & DE & SA & CN --> CUE[CombatSoundCue: SwingWhoosh, SwingShing, AttackerVoice, Impact, ImpactCrit, ShieldBlock, Miss, TargetDamageVoice, DeathVoice]
  CUE --> SINK[CombatSoundCueSink - the only terminal]
  SINK --> DISP[CharacterCombatAudioDispatch.PlayCombatWave: explicit radius]
  PH --> RE[CombatReactionSink -> Entity.PlayHitReaction: animation only]
```

Flags that steer sound: the Attack row's crit / miss / shield / soulshot. Weapon and armor selection stays in
`CombatHitSoundResolver`; voices come from the ChrSound banks (`AttackVoiceSelector`: weapon class from the sequence,
Special bank with a soulshot) and npcgrp.
