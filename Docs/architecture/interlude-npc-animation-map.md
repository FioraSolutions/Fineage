# Interlude: мобы, NPC и анимации — карта исходников (#2426)

Исследование для [#2426](https://github.com/FioraSolutions/Fineage/issues/2426). Связанный плейтест [#2423](https://github.com/FioraSolutions/Fineage/issues/2423) (быстрый `sit` у MOrc).

**Источники оригинала (цитируемые):**

| Слой | Путь на Mac |
|------|-------------|
| DAT `npcgrp` (схема + TSV) | `Fineage-ref-extracted/dat/tsv/npcgrp.tsv`, `tools/interlude-extract/ddf/Interlude/npcgrp.ddf` |
| UE2 Engine | `Fineage-ref-extracted/scripts/Engine.u/Pawn.uc`, `Actor.uc` |
| `MeshAnimation` / notify layout | `tools/interlude-extract/MeshAnimationNotifyReader.java`, `l2-unity/docs/interlude-ref/packages/exports.part03.tsv` (ukx) |
| Классы `LineageMonster.*` / `LineageNPC.*` | Пакеты `LineageMonster.u` / `lineagenpc.u` (экспорты в `l2-unity/docs/interlude-ref/packages/`); **отдельных `.uc` классов в `Fineage-ref-extracted/scripts/` нет** — поведение pawn + данные из `npcgrp` и MeshAnimation |
| Runtime-таблица клиента | `l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt` (расширенный дамп поверх DAT) |

**Fineage:** парсер `NpcgrpTable`, модель `Npcgrp`, спавн `EntitySpawnShared`, анимации `AnimationManager` + `BaseAnimationController` / `NetworkAnimationController` (отдельных `NpcAnimationController` / `UserAnimationController` **нет** — сетевые NPC/мобы и удалённые игроки идут через `NetworkAnimationController`, локальный герой — `PlayerAnimationController`).

---

## 1. Конвейер данных (высокий уровень)

```mermaid
flowchart LR
  subgraph original [Interlude client]
    DAT[npcgrp.dat]
    UC[Engine.u Pawn / Actor]
    UKX[MeshAnimation в .ukx]
    DAT --> FL2[FL2NpcData native]
    FL2 --> Pawn[APawn spawn]
    UKX --> PlayAnim[PlayAnim / LoopAnim]
    UC --> PlayAnim
  end
  subgraph fineage [Fineage Unity]
    Classic[Npcgrp_Classic.txt]
    Parser[NpcgrpTable]
    Model[ModelTable prefab]
    Net[NetworkAnimationController]
    Classic --> Parser
    Parser --> Spawn[EntitySpawnShared]
    Model --> Spawn
    Spawn --> Net
    Packets[Zone EntitySpawn / stats] --> Spawn
    AnimTween[AnimTween + AnimNotify TSV] --> Loco[PlayerLocomotionPlayback / LocomotionGait]
    Loco --> Net
  end
```

---

## 2. `NpcGrp` — полная карта полей

### 2.1. Схема DAT (30 колонок, protocol 413)

Описание полей: `tools/interlude-extract/ddf/Interlude/npcgrp.ddf:8-47`.

| # | Поле DAT (ddf) | Смысл в оригинале | Пример (gremlin 20001) |
|---|----------------|-------------------|-------------------------|
| 1 | `tag` | Ключ npc id | 20001 |
| 2 | `class` | Класс pawn `LineageMonster.*` / `LineageNPC.*` | `LineageMonster.gremlin` |
| 3 | `mesh` | SkeletalMesh `Package.name` | `LineageMonsters.gremlin_m00` |
| 4–5 | `cnt_tex1`, `tex1[]` | Текстуры слота 1 | часто пусто для монстров |
| 6–7 | `cnt_tex2`, `tex1[]` | Второй набор текстур (legacy C4) | 0 / [] |
| 8–9 | `cnt_dtab1`, `dtab1[]` | **property_list**: пары skillId;level (раса 4416, пассивы) | `[4416,13]` |
| 10 | `npc_speed` | Множитель скорости анимации/движения шаблона (float, у elite gremlin `2.4`) | `1.0` |
| 11–12 | `unk0_cnt`, `unk0_tab[]` | В ddf: заглушка, всегда 0 в Interlude | `[]` |
| 13–14 | `cnt_snd1`, `snd1[]` | Звуки атаки (оружие) | `[""]` |
| 15–16 | `cnt_snd2`, `snd2[]` | Звуки попадания по броне | `MonSound.Hit_*` |
| 17–18 | `cnt_snd3`, `snd3[]` | Звуки урона (voice) | `MonSound.gremlin_dmg_*` |
| 19–21 | `rb_effect_on`, `rb_effect`, `rb_effect_fl` | Условная аура «rainbow» на mesh | 0 |
| 22–23 | `unk1_cnt`, `unk1_tab[]` | Список quest id для клиентской метки (см. `l2-unity/docs/interlude-ref/binaries/quest-marks-engine.md`) | `[0]` |
| 24 | `effect` | Эффект удара по умолчанию | `LineageEffect.p_u002_a` |
| 25 | `UNK_2` | Не разобрано | 0 |
| 26–28 | `sound_rad`, `sound_vol`, `sound_rnd` | Параметры 3D-звука NPC | 50, 250, 70 |
| 29 | `quest_be` | Quest beacon related | 0 |
| 30 | `class_lim_?` | Ограничение класса (1 = starter mobs) | 1 |

TSV: `Fineage-ref-extracted/dat/tsv/npcgrp.tsv:1-2`.

### 2.2. Расширения `Npcgrp_Classic.txt` (не в DAT ddf)

Строка gremlin в runtime-файле добавляет коллизию, HP, слоты, drawscale, звук диалога, deco и т.д. (`Npcgrp_Classic.txt`, поля `collision_*`, `drawscale=-1.0`, `org_hp`, `slot_*`, `deco_effect`, `quest`, `sound_radius` …).

### 2.3. Масштаб и коллизия в оригинале

| Механизм | Оригинал | Fineage |
|----------|----------|---------|
| Радиус / высота коллизии | В Classic-дампе: UU → метры при спавне; плюс класс pawn в `Engine.u` (`CollisionRadius`, `CollisionHeight`, `DrawScale`, `DrawScale3D` на `Actor`) — для монстров часто из mesh + grp | `NpcgrpTable` парсит `collision_radius` / `collision_height` → `Npcgrp` → `EntitySpawnShared.ApplyNpcIdentity` → `Appearance` (`EntitySpawnShared.Npc.Core.cs:27-28`) |
| Визуальный масштаб mesh | `DrawScale` / `DrawScale3D` на actor-классе и/или в Classic (`drawscale`, отрицательное = «не трогать»?) | Поле `drawscale` в Classic **не парсится**; эвристика `ApplyNpcCollisionVisualScale` растягивает root, если bounds &lt; 45% `CollisionHeight` (`EntitySpawnShared.Npc.Helpers.cs:204-237`) |
| `npc_speed` | Множитель шаблона (разные строки одного gremlin: 1.0 vs 2.4 в TSV) | Парсится в `Npcgrp.Speed` (`NpcgrpTable.Lookup.Core.cs:60-61`) **нигде не читается** в runtime C# |

### 2.4. Оружие, эффекты, звук

| Поле | Оригинал | Fineage | Разрыв |
|------|----------|---------|--------|
| `slot_rhand` / `slot_lhand` (Classic) | Стартовое оружие NPC | `npcgrp` + override `NetNpcSession` equipment (`EntitySpawnShared.Npc.Core.cs:15-24`) | OK для spawn |
| `dtab1` / `property_list` | Пассивы / раса для UI | `ParsePropertyList` → TargetWindow (`NpcgrpTable.Lookup.Core.cs:92-94`) | Не влияет на бой клиента |
| `attack_sound1`, `defense_sound1`, `damage_sound` | AnimNotify / ChrSound | Парсятся; банк ChrSound из `damage_sound` (`NpcChrSoundBankResolver`, `CharacterAnimationAudioHandler`) | `attack_sound1`, `defense_sound1`, `attack_effect` **не подключены** к удару |
| `effect` | Hit FX | Парсится в `AttackEffect` | Нет единого wiring на `HitManager` для всех NPC |
| `rb_effect*`, `sound_rad/vol/rnd` | Аура + 3D audio rolloff | **Не в `Npcgrp`** | `NpcDecoEffectsTable` — отдельный CSV (`NpcDecoEffectsTable.Core.cs:16`), параллельный путь |
| `unk1_tab` (quests) | Quest mark на NPC | Не парсится из Classic `quest={}` | Серверные метки ≠ retail npcgrp list (`quest-marks-engine.md`) |

### 2.5. Таблица «поле → Fineage → разрыв» (сводка)

| Поле / формула (оригинал file:line) | Как в Fineage (file:line) | Разрыв / баг |
|-------------------------------------|---------------------------|--------------|
| ddf `npcgrp` 30 полей (`npcgrp.ddf:8-47`) | Парсится ~15 ключей Classic (`NpcgrpTable.Lookup.Core.cs:34-95`) | `drawscale`, `collision_*_2`, `ground_high/low`, `texture_name_second`, `deco_effect` в Classic, `quest`, звуковые радиусы, `slot_chest`, `Silhouette`, summon-поля **игнорируются** |
| `npc_speed` (`npcgrp.ddf:18`) | `Npcgrp.Speed` (`Lookup.Core.cs:60-61`) | **P0:** не применяется к GroundSpeed / animator rate (elite mobs должны двигаться/анимироваться быстрее) |
| `FL2NpcData` + mesh (`engine.dll` `?CheckResource@FL2NpcData@@...`) | `ModelTable.GetNpc(mesh)` (`EntitySpawnShared.Core.cs:44-59`) | Fallback mesh substitution логируется; нет проверки текстур `tex1[]` из DAT при пустом Classic |
| `collision_height/radius` Classic | `/ L2WorldUnits.UuPerMeter` (`Lookup.Core.cs:63-67`) → CC (`ApplyNpcCollisionVisualScale`) | **P1:** эвристический scale mesh ≠ `DrawScale` класса; `collision_radius_2/height_2` игнор |
| `org_hp` Classic | `SeedNpcHpFromGrp` с guard `MaxHp>1` (`Npc.Helpers.cs:54-69`) | OK (не затирает zone spawn) |
| `class` → `LineageMonster.*` | `EntityType` из prefab + `NetNpcSession.IsAttackable` (`Core.cs:64-69`) | OK |
| `LineageMonster.u` / `LineageNpc.u` class defaults | Нет чтения `.u` defaultproperties при spawn | **P2:** Speed/Collision на классе pawn не мержатся с grp |

---

## 3. Анимации — оригинал UE2 / L2

### 3.1. API воспроизведения

| API | Оригинал | Fineage |
|-----|----------|---------|
| `PlayAnim(Sequence, Rate, TweenTime, Channel)` | `Fineage-ref-extracted/scripts/Engine.u/Actor.uc:701-702` (native) | Нет прямого вызова; Unity `Animator` + `CrossFadeInFixedTime` |
| `LoopAnim(...)` | `Actor.uc:704-705` | Looping clips в импорте + SMB для NPC wait (`NpcIdleAnimationBootstrap.cs:37-47`) |
| `PlayAnimUM(...)` (L2 pawn) | `Pawn.uc:1143-1144` | Логика размазана по `AnimationManager`, state machine, SMB |
| `MeshAnimation` sequences | Native: `rate`, `frameCount`, notifies (`MeshAnimationNotifyReader.java:39-48`) | `AnimNotifyTable` + `AnimTweenTable`; импорт `.anim` в `Resources/Data/Animations/` |
| `AnimNotify` | `Fineage-ref-extracted/scripts/Editor.u/AnimNotify.uc:1` (stub class); реальные объекты в ukx | `AnimNotifyPlayback`, `AnimationEventForwarder` |

### 3.2. Скорости pawn (переменные `Engine.u/Pawn.uc`)

Ключевые поля (объявления):

```213:214:Fineage-ref-extracted/scripts/Engine.u/Pawn.uc
var float AttackSpeedRate;
var float NonAttackSpeedRate;
```

```354:376:Fineage-ref-extracted/scripts/Engine.u/Pawn.uc
var localized float WalkAnimRate[8];
var localized float RunAnimRate[8];
// … Atk*, SpAtk*, Cast*, Magic* …
var localized float SitAnimRate;
var localized float StandAnimRate;
```

Дефолты pawn (`GroundSpeed=600`, `WalkingPct=0.5`, `BlendChangeTime=0.25`, rate=1): `Pawn.uc:3486-3534`.

**Важно:** применение `AttackSpeedRate` / `NonAttackSpeedRate` к `PlayAnim` — **в native** (в `.uc` нет формул). В Fineage эквиваленты разнесены по каналам `AnimPlayback` (`AnimPlayback.cs:4-11`).

### 3.3. Формулы скорости (Fineage ↔ ожидаемый retail)

Ниже — **текущая реализация Fineage** с привязкой к UE2-комментариям в коде; для полного bitwise-совпадения с `Engine.dll` нужен отдельный reverse `#2423`.

#### Бег / ходьба (locomotion)

Оригинал (документировано в коде): `PlayAnim rate = Velocity / GroundSpeed`, цикл последовательности: `officialSeconds = frameCount / rate` (ukx).

Fineage:

```44:58:l2-unity/Assets/Scripts/Fineage.Domain/Anim/LocomotionGait.cs
public static float PlaybackRateForSequence(
    float currentMetersPerSecond,
    float authoredMetersPerSecond,
    float unityClipLength,
    float officialCycleSeconds,
    ...
) {
    float speedRatio = currentMetersPerSecond <= 0.001f ? 1f : currentMetersPerSecond / authoredMetersPerSecond;
    float importScale = unityClipLength / officialCycleSeconds;
    return Mathf.Clamp(speedRatio * importScale, minRate, maxRate);
}
```

Источник скоростей:

- **Текущая** planar speed: `Entity` stats / `StatsConverter` (`Entity.Locomotion.Helpers.cs:30-49`).
- **Authored GroundSpeed:** `BaseRunSpeed` / `BaseWalkingSpeed` с сервера (`Entity.Locomotion.Helpers.cs:56-63`), **не** `npcgrp.npc_speed`.
- Цикл клипа: `AnimNotifySequenceResolver` + `AnimNotifyTable` (`PlayerLocomotionPlayback.cs:164-187`).

Пайплайн NPC и игрока общий: `PlayerLocomotionPlayback` (`PlayerLocomotionPlayback.cs:4-7`).

#### Физическая атака (`patkspd`)

```17:27:l2-unity/Assets/Scripts/Animation/BaseAnimationController.Playback.Core.cs
public void UpdateAnimatorAtkSpdMultiplier(float clipLength) {
    if (_pAtkSpd <= 0f) return;
    float newAtkSpd = clipLength * 1000f / _pAtkSpd;
    DriveFloat("patkspd", newAtkSpd);
}
```

`_pAtkSpd` — с сервера (мс на цикл атаки). Это канал **AttackSpeedRate** для swing states.

#### Магический каст

Фазы cast / MagicShot — `CastClipPlayable`, `SkillAnimationResolver`, отдельные speed на phase playable (`AnimPlayback.cs:8`); `MAtkSpd` на entity (`Entity.Combat.Core.cs:61-63`).

#### Сидение / `sitwait` / `stand` (#2423)

Оригинал: отдельные `SitAnimRate`, `StandAnimRate`, множитель `NonAttackSpeedRate` (`Pawn.uc:214,375-376`); UI показывает ground speed с `fNonAttackSpeedModifier` (`Interface.u/DetailStatusWnd.uc:156-189` в `Fineage-ref-extracted`).

Fineage:

1. `PlaySitClip` → `PlayExactAnimatorState("sit")` для героя (`EntityActionVisual.Visual.Helpers.cs:171-175`).
2. `PlayExactAnimatorState` → `AnimPlayback.PrepareGesture` → `patkspd=1`, `animator.speed=1` (`AnimationManager.MonsterHelpers.Helpers.cs:61-72`).
3. **Нет** умножения на `NonAttackSpeedRate`, `SitAnimRate`, `fNonAttackSpeedModifier`.

**P0 (#2423):** retail, вероятно, играет `sit`/`sitwait` с `Rate` функцией от `NonAttackSpeedRate` × per-body `SitAnimRate`; Fineage проигрывает клип с фиксированным gesture rate → визуально быстрее при том же wall-clock.

#### CrossFade / TweenTime

UE2: параметр `TweenTime` в `PlayAnim` (`Actor.uc:702`). Fineage: `LocomotionCrossFadeDefaults.FixedDuration = 0.15f` (`LocomotionCrossFadeDefaults.cs:7-8`), `BlendChangeTime=0.25` из Pawn defaults **не связан**.

### 3.4. AnimNotify, root motion, hit frames

| Аспект | Оригинал | Fineage |
|--------|----------|---------|
| Notify list | `MeshAnimationNotifyReader` — полный список (time, function, object) | `anim-sequence-notifies.tsv`, тесты `AnimNotifyTableEditModeTests` |
| AttackShot / preShot | `shotTime`, `preShotTime` в sequence (`MeshAnimationNotifyReader.java:44-46`) | `AnimationManager.GetOverrideEventTimeByName`, fallback `SkillAnimationDatabase.OfficialAttackShotSeconds` |
| Звук шага | Notify → ChrSound | `AnimNotifyPlayback` + surface tables |
| Root motion | Кости движения в ukx tracks (reader **пропускает** keyframe tracks, `MeshAnimationNotifyReader.java:14-15`) | Locomotion через **stride catalog** + speed ratio, не root bone extract |

### 3.5. Контроллеры и дублирующие пути

| Роль | Класс Fineage | Примечание |
|------|---------------|------------|
| Локальный игрок | `PlayerAnimationController` | State machine + `AnimationManager` |
| NPC / моб / remote user | `NetworkAnimationController` : `BaseAnimationController` | Spawn: `EntitySpawnShared.InitializeNpcAnimation` |
| Общая логика rate | `BaseAnimationController`, `AnimPlayback`, `LocomotionGait` | |
| NPC clip override | `NpcAnimationClipBinder` + `InterludeAnimationClipResolver` | Только слоты `atk01/wait/walk/run/atkwait` (`NpcAnimationClipBinder.cs:10`) |
| Idle / SpWait | `NpcIdleScheduler`, `NpcWaitClipResolver` | Отдельно от player social anim |

**Дубли:**

- Скорость движения: **серверные** stats vs неиспользуемый `npcgrp.npc_speed`.
- Deco: `deco_effect` в Classic vs `Npc_deco_effects.csv`.
- Масштаб: `drawscale` Classic vs эвристика `ApplyNpcCollisionVisualScale`.
- Sit rate: gesture path vs pawn `NonAttackSpeedRate` (players only today).

---

## 4. Экспорт анимаций (`tools/`)

| Tool | Назначение |
|------|------------|
| `interlude-extract/MeshAnimationNotifyReader.java` | Lossless notify dump из ukx |
| `interlude/anim_meter_patch.py` | Пост-обработка метров/stride |
| `lineagewarrior/generate_lineagewarrior_anim_table.py` | Таблица алиасов warrior |
| `skill-parity/rebake-player-anims.sh` | Rebake player clips |
| `anim-keyreduce/anim_keyreduce.py` | Сжатие ключей |

Gap: нет CI-гарда «каждое поле `npcgrp` Classic либо парсится, либо в allowlist ignored с тикетом».

---

## 5. План исправлений (приоритет)

### P0

1. **`npc_speed` → locomotion:** при spawn NPC применять множитель к authored run/walk **или** к `run_speed`/`walk_speed` animator floats; тест: gremlin id `30940` (`npc_speed=2.4` в TSV `l2-unity/docs/interlude-ref/dats/npcgrp.tsv`) vs `20001`.
2. **Sit / stand rate (#2423):** для posture clips умножать playback на `NonAttackSpeedRate` × `SitAnimRate` / `StandAnimRate` (значения из `LineageWarriorAnimAlias` / pawn defaults per race); EditMode: wall-clock `sit` MOrc vs `frameCount/rate` из AnimNotify row.
3. **Парсер coverage:** явный allowlist игнорируемых Classic-полей + ошибка на неизвестный ключ в dev-режиме.

### P1

4. **`drawscale` + `DrawScale3D`:** читать из Classic; применять на spawn вместо/вместе с эвристикой bounds (согласовать с `L2ActorMeshPolicy`).
5. **Звук/FX из grp:** wiring `attack_sound1`, `defense_sound1`, `attack_effect` в `HitManager` / `NpcAnimationAudioHandler` с логом при miss.
6. **`collision_radius_2/height_2`:** выяснить семантику (ride / second capsule) и сопоставить с `CharacterController`.

### P2

7. **Merge `LineageMonster.u` defaults** (Speed, CollisionRadius) с grp при отсутствии в Classic.
8. **Quest list `unk1_tab`:** клиентский quest mark по npcgrp (см. `quest-marks-engine.md`) vs серверный `QuestMachine.NpcMarks`.
9. **TweenTime parity:** привязать crossfade durations к `BlendChangeTime` / AnimTween exit table per transition.

---

## 6. Автоматические гарды (предложение)

| Guard | Тип | Что проверяет |
|-------|-----|----------------|
| `NpcgrpClassicFieldCoverageTests` | `tools/client-domain.Tests` | Каждый ключ в `Npcgrp_Classic.txt` ∈ {parsed keys} ∪ documented ignore set |
| `NpcSpeedAppliedEditModeTests` | EditMode | После spawn monster с `npc_speed≠1` animator `run_speed` или `UnitySpeedRun` отличается от baseline |
| `SitWallClockVsUkxRateTests` | EditMode | Для MOrc `sit`: длительность CrossFade state ∈ [0.9,1.1]× `(frames/rate)` из `AnimNotifyTable` |
| `NpcgrpUnusedSpeedScanner` | source scanner (full CI) | Запрет `npcgrp.Speed` без use-site кроме parser |
| Расширение `NpcAnimCatalogEditModeTests` | EditMode | Уже есть (#2352); добавить LineageMonsters пакет mandatory sequences `Wait/Run/Walk/Atk01` |

---

## 7. Главные выводы (кратко)

1. **Модель `Npcgrp` урезана** относительно DAT + Classic: критичный **`npc_speed` не используется**; **drawscale** и звуковые поля grp не влияют на runtime.
2. **Анимации NPC** делят locomotion-пайплайн с игроком (хорошо), но **posture/combat rate** не воспроизводят UE2 `AttackSpeedRate` / `NonAttackSpeedRate` / per-anim `*AnimRate[]` из `Pawn.uc`.
3. **Классы `LineageMonster` / `LineageNpc`** в репозитории представлены пакетами и `npcgrp.class`, не `.uc` — карта опирается на `Engine.u` + DAT + ukx dumps.
4. Отдельные контроллеры `NpcAnimationController` / `UserAnimationController` **не существуют**; аудит должен ссылаться на `NetworkAnimationController` + `PlayerAnimationController`.

---

*Документ: research only, код не менялся. Issue: #2426. Связь: #2423 (sit speed).*