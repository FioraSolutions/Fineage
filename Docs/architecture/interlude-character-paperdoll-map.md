# Карта: персонаж, причёска, экипировка и paperdoll (Interlude → Fineage)

Исследование для [#2424](https://github.com/FioraSolutions/Fineage/issues/2424); диагностика симптомов [#2423](https://github.com/FioraSolutions/Fineage/issues/2423) (MOrc hair + sit, Training Gloves `item_id=2368`, быстрый sit).

**Источники оригинала:** `Fineage-ref-extracted` (`Engine.u`, DDF/TSD dat, `nwindow.dll.strings.tsv`). **`LineageWarrior.u` / `LineagePawn` в распакованных `.uc` на диске нет** — логика кости/сокетов частично восстанавливается из `Engine.u/Pawn.uc` + dev-строк `nwindow.dll` + каталога `l2-unity/docs/interlude-ref/dats/*.tsv`.

---

## 1. Конвейер в оригинале (Interlude)

```mermaid
flowchart LR
  subgraph dat [Client .dat]
    CharGrp[chargrp.dat]
    ArmorGrp[armorgrp.dat]
    WeaponGrp[weapongrp.dat]
  end
  subgraph unreal [Unreal / LineageWarrior]
    Pawn[Engine.u Pawn / LineagePawn]
    SubMesh[SubMeshes 9 + руки + плащ]
  end
  subgraph assets [Пакеты]
    SKM[SkeletalMesh _u/_l/_g/_b/_f/_ah/_bh]
    WP[LineageWeapons *_wp]
  end
  CharGrp --> Pawn
  ArmorGrp --> Pawn
  WeaponGrp --> Pawn
  SKM --> SubMesh
  WP --> Pawn
```

### 1.1 `chargrp.dat` — поля (DDF)

Полная схема записи: `tools/interlude-extract/ddf/Interlude/chargrp.ddf` (строки 8–43): `face_icon`, счётчики `cnt_hm`/`cnt_ht`/`cnt_fm`/`cnt_ft`, массивы `hair_mesh[]`, `hair_tex[]`, `face_mesh[]`, `face_tex[]`, `body_mesh[4]`, `body_tex[4]`, `attack_eff`, `walkanimframe`, звуки удара/брони/голоса по типам оружия (`voice_snd_hand`, `voice_snd_1hs`, … `voice_snd_fist`).

Распакованный TSV (15 строк — шаблоны иконок лобби, не отдельная строка на каждую причёску): `Fineage-ref-extracted/dat/tsv/chargrp.tsv:1` (заголовок), `…:12` — строка с лицами орка: `face_mesh` → `Orc.MOrc_m000_f`, `body_mesh` → слоты `u/l/g/b`.

**Именование причёсок в рантайме (не из chargrp напрямую):** dev-инструмент `NCPawnViewer` в `nwindow.dll` собирает mesh name по шаблонам (`Fineage-ref-extracted/binaries/nwindow.dll.strings.tsv:17361–17371`):

| Шаблон | Назначение |
|--------|------------|
| `%s.%s_m00%d_m0%d_ah` / `_bh` | передняя / задняя часть, стиль `%d`, цвет `t0%d` |
| `AH & BH TOGETHER` | оба куска вместе |
| `BH(%d):` / `AH(%d):` | UI выбора |

То есть **стиль и цвет кодируются в имени mesh** (`m00{style}_m0{color}_ah|bh`), а `chargrp` даёт в основном **базовые тела и звуки**, не полный каталог стилей.

### 1.2 `Engine.u` — `Pawn` (скелет, слоты mesh, оружие)

Ключевые поля paperdoll на акторе (`Fineage-ref-extracted/scripts/Engine.u/Pawn.uc`):

| Механика | Строки | Смысл |
|----------|--------|--------|
| `SubMeshes[9]` + instances | 139–146 | До 9 подмешей тела/доспехов |
| `RightHandMesh` / `LeftHandMesh` | 140–142 | Оружие на руках |
| `RightHandBone` / `LeftHandBone` | 153–154 | Сокеты (`Weapon_R_Bone` / `Weapon_L_Bone` в FBX) |
| `HeadBone` | 160 | Голова |
| `WeaponType` enum (HAND…DUALFIST) | 30–39 | Индекс стойки анимации (см. Fineage `LineageWarriorAnimAlias`) |
| `HairAcceMeshOrigin[2]` | 613–614 | Смещения аксессуаров волос |
| `ChairSitAnimName[8]` … | 282–284, 725–739 | Sit / wait / stand **по `CurWeaponType`** |
| `NonAttackSpeedRate` | 214, 3487 | Множитель скорости небоевых анимаций (дефолт 1.0) |
| `bHideRightHandMesh` в `AnimEnd` | 3146–3147 | Скрытие оружия на границе анимации |

`SetMesh()` в декомпиляте — заглушка (`Pawn.uc:2513–2521`); фактическая сборка mesh — **native** (в `.uc` не развёрнута).

### 1.3 `armorgrp.dat` — раса/пол и слот тела

Схема: `tools/interlude-extract/ddf/Interlude/armorgrp.ddf:8–72` — `body_part` + 18 MTX-колонок `m_HumnFigh` … `f_OrcMage` и `*_add` (вторичный mesh/текстура).

Пример строки TSV: `Fineage-ref-extracted/dat/tsv/armorgrp.tsv:1` — `body_part=10`, per-race JSON `{mesh,tex}`.

### 1.4 `weapongrp.dat` — оружие и кисти

Схема: `tools/interlude-extract/ddf/Interlude/weapongrp.ddf:8–55` — отдельно **`body_part`** (строка 28) и **`handness`** (строка 29); mesh/texture парами `wpn_mesh[]`, `wpn_tex[]`.

**Training Gloves `id=2368`** (`l2-unity/docs/interlude-ref/dats/weapongrp.tsv:385` / `Weapongrp_interlude.txt`):

| Поле (DDF) | Значение |
|------------|----------|
| `body_part` | 14 |
| `handness` | **7** (в retail = индекс **DUALFIST** / `Pawn.WeaponType`) |
| `weapon_type` | 5 (колонка «fist» в таблице) |
| `wpn_mesh` | дважды `LineageWeapons.training_gloves_m00_wp` |

---

## 2. Конвейер Fineage (Unity)

```mermaid
flowchart TB
  Net[NetPaperdoll / spawn] --> App[PlayerAppearance + PaperDollSelection]
  App --> UG[UserGear / Gear]
  UG --> MT[ModelTable Resources]
  UG --> SMS[SkinnedMeshSync на anim root]
  MT --> Hair[Orc/Hair MOrc_h_style_color_ah|bh]
  MT --> Wpn[LineageWeapons prefab]
  Tables[ArmorgrpTable / WeapongrpTable] --> UG
```

### 2.1 Загрузка таблиц

| Таблица | Парсер | Оригинальные поля |
|---------|--------|-------------------|
| Weapongrp | `WeapongrpTable.Lookup.cs:8–117` | Колонки Interlude по константам; **mesh/tex** через `WeapongrpHandMeshes.ApplyInterludeMeshes` |
| Armorgrp | `ArmorgrpTable.Lookup.Core.cs:57–100` | `body_part`, `armor_type`, pdef, per-race MTX |
| Chargrp | **нет runtime-парсера** | Только `chargrp.txt` в StreamingAssets для справки; внешность из `ModelTable` + хардкод путей |

**Критичный разрыв Weapongrp:** `grp.BodyPart = BodyPartFromInterlude(handness)` (`WeapongrpTable.Lookup.cs:112–113`, `213–223`) — в код попадает **`handness`, а не `body_part`** из dat. Для 2368 оба дают `lrhand` (handness 7 → default), но для других строк расхождение `body_part` vs `handness` возможно.

**Критичный разрыв weapon kind:** `WeaponTypeParser.FromInterlude(handness, weaponTypeCode)` (`WeaponType.cs:102–132`) при `weapon_type == 5` всегда возвращает **`WeaponType.fist`**, **не смотря на `handness == 7`**. Retail token для кистей — **dualfist** (`LineageWarriorBodyWeapon.cs:82–96`, `ParseByHandness` case 7 тоже возвращает `fist` — `WeaponType.cs:245–246`).

### 2.2 Paperdoll ↔ сеть

Индексы слотов: `Fineage.Networking/NetPaperdoll.cs:7–26` (`RightHand = 7`, `LeftHand = 8`, `Gloves = 9`, …).

Маппинг в `PaperDollSelection` / `PlayerAppearance`: `NetPaperdollApply.Helpers.cs:10–25`.

Экипировка рук: `Gear.Sync.Core.cs:12–71` — dual visual если `WeaponAttachLayoutResolver` (`WeaponAttachLayoutResolver.cs:14–17`) видит `dual` / **`dualfist`** / **`fist`**; для 2368 тип будет **`fist`**, dual-ветка **должна** включиться.

Точка входа мира: `Entity.Combat.Core.cs:25–30` → `SyncEquippedWeapons(RHand, LHand)`.

### 2.3 Волосы и лицо

| Шаг | Fineage |
|-----|---------|
| Выбор prefab | `ModelTable.CacheHair` (`ModelTable.Load.Helpers.cs:20–37`) — путь `{RaceFolder}/Hair/{Race}_h_{style}_{color}_ah/_bh`, **не** из `chargrp` `cnt_hm` |
| Установка | `UserGear.EquipAppearanceHair` (`UserGear.Apply.Core.cs:53–81`) — два root, контейнер gear |
| Синхронизация костей | `SkinnedMeshSync.SyncMesh` → `RemapToSkeleton` (`SkinnedMeshSync.Lifecycle.cs:74–101`, `SkinnedMeshSync.Sync.Core.cs:7–106`) |

Правила remapping:

- Косметические кости (`Dummy*`, `Sword Bone`, …): `EnsurePartBoneOnAnimSkeleton` (`SkinnedMeshSync.PartSkeleton.cs:94–173`) — rest bind из `_restLocal`, родитель с anim skeleton.
- «Чужой» hair chain (0 совпадений имён): `AttachForeignHairChain` (`SkinnedMeshSync.Sync.Helpers.cs:100–146`) — **только не-`Bip01*` корни**, zero local на head.
- Face с dominant root `hair01`: `TryDriveRootWeightedFaceFromHead` (`Sync.Helpers.cs:429–474`) — **`IsSkullBone` для `hair01` отключён на hair SMR** (`486–487`).

### 2.4 Доспехи

`UserGear.SyncEquippedArmor` (`UserGear.Ops.Core.cs:5–28`) — chest/legs/gloves/feet, naked id fallback.

Per-race mesh из `Armorgrp` → `CharacterArmorDresser` / `EquipArmor` (слой `Gear` + `ArmorMaterialSlots`).

### 2.5 Оружие на сокетах

`WeaponAttachProfileResolver` (`WeaponAttachProfileResolver.cs:34–40`) — dual: правый `grp.Model`, левый `WeapongrpHandMeshes.ModelForHand`, зеркалирование если mesh один (`WeapongrpHandMeshes.cs:72–77`).

Сокеты: `WeaponSkeletonSocketMap.cs:10–15` → `Weapon_R_Bone` / `Weapon_L_Bone`.

Prefab 2368: `Assets/Resources/Data/Animations/LineageWeapons/training_gloves_m00_wp.prefab`.

### 2.6 Сидение (sit)

Сервер → `PostureTracker` → `PlaySitClip` (`EntityActionVisual.Visual.Helpers.cs:135–175`) → `AnimationManager.PlayExactAnimatorState(..., "sit")` (`AnimationManager.MonsterHelpers.Helpers.cs:44–77`) — **фиксированный CrossFade, длительность из clip**, без чтения `NonAttackSpeedRate` из Pawn.

Клип MOrc: `MOrc_m000_b.ao_ChairSit_MOrc.anim` — `m_SampleRate: 24`, `m_StopTime: 2.2083335` (~2.21 с).

---

## 3. Сводные таблицы «оригинал → Fineage → разрыв»

### 3.1 CharGrp / волосы / лицо

| Поле / механика в оригинале | Источник | Как в Fineage | Разрыв / баг |
|----------------------------|----------|---------------|--------------|
| `cnt_hm`, `hair_mesh[]` — число стилей | `chargrp.ddf:10–14` | Фиксированные `HAIR_STYLE_COUNT` / `CacheHair` | Стили не валидируются по dat; отсутствие mesh = throw в `EquipAppearanceHair` |
| Имена `_ah` / `_bh` по style/color | `nwindow.dll.strings.tsv:17365–17371` | `ModelTable` + `CharacterHairMeshQuery` | OK при наличии prefab |
| Привязка к `HeadBone` / скелету | Native Pawn + mesh bind | `SkinnedMeshSync` | См. #2423; MOrc `_bh` использует **Dummy10–18** (FBX), не `hair01` |
| `face_mesh[]` / `face_tex[]` | chargrp TSV | `ModelTable.CacheFaces` `{Race}_f_{index}` | Текстуры лица chargrp не читаются построчно |
| `walkanimframe` | chargrp | Локомоция через UKX/clip + `LocomotionRates` | Прямой tie к chargrp нет |
| `voice_snd_*` | chargrp | Отдельные таблицы звуков боя | Поля chargrp не импортированы |

### 3.2 Engine Pawn / SkinnedMeshSync

| Оригинал | `Pawn.uc` | Fineage | Разрыв |
|----------|-----------|---------|--------|
| `SubMeshes[9]` | 139 | Отдельные GameObject слоты под gear container | Другая иерархия, но единый `SkinnedMeshSync` |
| Rest pose + anim | Native | `CaptureAnimRestPose` / `_restLocal` (`Lifecycle.cs:24–71`) | Синтез костей только из **rest**, не live — OK если все weights на anim hierarchy |
| Hair accessory origin | 613–614 | Нет явного аналога | Возможный дрейф аксессуаров |
| Chair sit по weapon type | 282–284, 725–727 | Один state `sit` в Mecanim | Упрощение; скорость не из `NonAttackSpeedRate` |

### 3.3 Armorgrp

| Поле | DDF / TSV | Fineage | Разрыв |
|------|-----------|---------|--------|
| `body_part` | `armorgrp.ddf:28` | `ItemSlotParser.FromInterludeArmor` | OK |
| `m_OrcFigh` … MTX | 49–52 | `ArmorgrpTable` + dresser | `*_add` вторичные mesh — проверить покрытие тестами |
| `att_eff`, `mpbonus` | DDF | Частично / эффекты отдельно | GAP |
| `item_sound[]` | DDF | Не все слоты | GAP |

### 3.4 Weapongrp / кисти

| Поле | Оригинал 2368 | Fineage | Разрыв |
|------|---------------|---------|--------|
| `handness=7` | DUALFIST weapon index | Парсится, но `WeaponType` → **`fist`**, не `dualfist` | Аним/token: `LineageWarriorBodyWeapon` смотрит **Handness**, визуал — `WeaponType` |
| `weapon_type=5` | Fist kind | `FromInterlude` case 5 → `fist` | **Handness 7 не переводится в `dualfist`** |
| Dual mesh | 2× same wp mesh | `EquipLeftAndRightWeapon` если `SyncAsDualSameId` | Для `fist` флаг true — **должно** цеплять обе руки; если нет в игре — искать сбой **spawn/paperdoll/LoadMesh/порядок с gloves** |
| `body_part=14` | dat | **Игнорируется**; BodyPart из handness | Потенциальные ошибки на других id |

### 3.5 Дубли и костыли

| Проблема | Где |
|----------|-----|
| Два пути hair bind: full remap vs `AttachForeignHairChain` vs `TryDriveRootWeightedFaceFromHead` | `SkinnedMeshSync.Sync.Core.cs:67–80` |
| `WeaponType.fist` vs `dualfist` vs handness 7 | `WeaponType.cs`, `LineageWarriorBodyWeapon.cs` |
| Chargrp vs `ModelTable` конвенции имён | chargrp не парсится |
| `TablePacketServices.*.Instance` legacy | `ModelTable.cs:10–16` (вне scope, но дубли с DI) |
| Устаревший комментарий в `CharacterDefaultEquipment.cs:11–12` | Утверждает только `fist` для dual — код layout шире |

---

## 4. Диагноз #2423 (корневые причины)

### 4.1 MOrc: причёска отрывается / парит, особенно на `sit`

**Наблюдение playtest:** стоя — зазор у виска; на `sit` задняя часть (`_bh`) «остаётся в воздухе» на высоте стойки.

**Структура ассета MOrc style 0 back hair:** `MOrc_m000_m00_bh.fbx` содержит полный дублирующий скелет `Bip01 …` (с пробелами в именах) и цепочки **`Dummy10`…`Dummy18`** (не `hair01`, в отличие от FDarkElf в тесте `Part_hair_joint_local_unchanged_when_animator_not_at_rest`).

**Механизм Fineage:**

1. После `SyncMesh` все `SkinnedMeshRenderer.bones` должны указывать на transform под **anim root** (`SkinnedMeshSyncPartBoneEditModeTests.Player_part_mesh_bones_bind_to_anim_skeleton`).
2. Косметика вешается через `EnsurePartBoneOnAnimSkeleton` с матрицами из **anim rest** (`PartSkeleton.cs:240–270`).
3. На позах с большим изгибом позвоночника/головы (sit) любой вес, остающийся на **неперемапленной** кости иерархии части, или ошибочный `rootBone`, даёт «застывший» объём — симптом «хвост висит там, где стоял».
4. Путь `AttachForeignHairChain` **пропускает** кости `Bip01*` (`Sync.Helpers.cs:122–123`) — для mesh, у которого significant weight на дублирующем `Bip01 Spine`/`head`, а не на head аним-скелета, поведение отличается от FElf/FDarkElf (`hair01`).

**Вероятная корневая причина:** неполный или неверный remap **MOrc `_bh`** (Dummy-цепочки / дублирующий позвоночник) при согласовании с anim rest; правка `!IsHairRenderer` в `TryDriveRootWeightedFaceFromHead` действительно **не затрагивает** `_bh` SMR. Ситуация усугубляется на `sit`, т.к. меняется ориентация `Bip01_head` / spine больше, чем в idle.

**Доп. фактор (стоя, «дыра у виска»):** рассинхрон `_ah` + `_bh` или rest bind головы vs тела (`CaptureAnimRestPose` до анимации — OK; расхождение face/hair rest FBX).

### 4.2 Быстрая анимация `sit`

**Оригинал:** `Pawn.NonAttackSpeedRate` (`Pawn.uc:214`, default `1.0` в defaultprops `3487`) масштабирует небоевые клипы; sit выбирается по weapon type (`ChairSitAnimName[CurWeaponType]`).

**Fineage:** `PlayExactAnimatorState` играет state `sit` с `CrossFadeInFixedTime` и **не применяет** `NonAttackSpeedRate` / server rate (`AnimationManager.MonsterHelpers.Helpers.cs:44–77`). Быстрее retail возможно если: (1) Mecanim state speed ≠ 1; (2) импортированный clip короче UKX (проверять `m_StopTime` против эталонного seq в `LineageWarrior`/ukx); (3) поверх sit накладывается locomotion rate.

### 4.3 Training Gloves (`item_id=2368`) не видны

**Факты dat:** handness **7**, dual mesh, `weapon_type` **5** (см. §1.4).

**Ожидаемое поведение Fineage:** `WeaponAttachLayoutResolver` treats `fist` as dual visual → `EquipLeftAndRightWeapon(2368)` → prefab на оба сокета.

**Вероятные корневые причины (по приоритету):**

1. **Paperdoll → `PlayerAppearance.RHand`:** предмет в БД `loc_data=7`, но на момент `EquipAllWeapons` поле пустое (ранний spawn без `NetPaperdollApply`) — только naked gloves mesh.
2. **`WeaponType` / classifier:** handness 7 не мапится в `dualfist` — анимация и attach-профиль могут расходиться; визуал dual для `fist` включён, но стоит проверить `ActivateDualHand` и кэш `ModelTable.CacheWeapons` для `training_gloves_m00_wp`.
3. **Перекрытие слотом `gloves`:** naked gloves (`EquipArmor` после оружия или наоборот) визуально перекрывают кисти без cutout для weapon mesh.
4. **Парсер игнорирует `body_part`** — для 2368 не ломает, для других dual items может.

---

## 5. План исправлений (единый путь, без хаков)

Приоритет = стабильность paperdoll pipeline для **всех** рас, не точечный MOrc.

### P0 — Семантика оружия (2368 и все handness 7)

1. **Единая модель grip:** после `FromInterlude`, если `handness == 7` → `WeaponType.dualfist` (согласовать с `LineageWarriorBodyWeapon.DualfistHandness` и `PlayerAnimWeapon.DualFist`), не полагаться только на `weapon_type`.
2. **`BodyPart` из колонки `body_part`**, не из `handness` (`WeapongrpTable.Lookup.cs:112`).
3. **Guard-тест:** `Weapongrp_2368_parses_as_dualfist_and_dual_layout` — table row → `WeaponType.dualfist`, `SyncAsDualSameId`, `OccupiesBothHands`.
4. **Guard-тест:** `Gear_equip_2368_spawns_two_training_gloves_meshes_on_MOrc` — EditMode, оба `Weapon_R/L_Bone` с mesh name `training_gloves`.

### P0 — Hair bind (MOrc и регресс всех рас)

1. **Один путь костей:** расширить `EnsurePartBoneOnAnimSkeleton` / remapping так, чтобы **все** weights MOrc `_bh` (Dummy*, дублирующий Bip01 с пробелами) оказывались под anim hierarchy; удалить зависимость от трёх веток там, где можно свести к remap + synthesized joints.
2. **Запрет live-world attach** для hair на позах отличных от rest (код `PlaceHairOnHeadLive` — только debug).
3. **Guards:**
   - Расширить `SkinnedMeshSyncPartBoneEditModeTests`: **MOrc `MOrc_m000_m00_bh` + sample `ChairSit` clip** — все bones under anim root; `Dummy10` parent chain к `Bip01_head`.
   - Параметризовать существующий hair rest test для **MOrc**, не только FDarkElf.
   - PlayMode/EditMode: после `sit` clip sample, bounds hair SMR центр следует head (delta < ε).

### P1 — Chargrp в архитектуру данных

1. Lossless loader `chargrp` → доменная модель (все поля DDF) + gap report неиспользуемых voice/walkanimframe.
2. `ModelTable`/hair: `cnt_hm` и шаблон mesh из chargrp как SoT для **валидации** Resources, не дублировать магические константы.

### P1 — Sit rate parity

1. Проброс множителя из данных pawn / server template в `PlayExactAnimatorState` для posture clips (аналог `NonAttackSpeedRate`).
2. Тест: сравнение длительности state `sit` MOrc с эталоном UKX (`m_StopTime` + sample rate) ±5%.

### P2 — Документация и CI

1. Скрипт `scripts/check-weapongrp-handness-dualfist.py` — все строки с `handness=7` → ожидаемый `WeaponType.dualfist` в emitted table snapshot.
2. Удалить вводящий в заблуждение комментарий `CharacterDefaultEquipment.cs:11–12`.

---

## 6. Связанные тесты уже в репозитории

| Тест | Покрытие |
|------|----------|
| `SkinnedMeshSyncPartBoneEditModeTests` | Part bones → anim skeleton, MOrc placeholder throw, FDarkElf hair rest |
| `UserGearHairEquipEditModeTests` | Equip hair roots под gear container |
| `WeapongrpHandMeshEditModeTests` | Mesh0/mesh1 left hand |
| `LineageWarriorBodyWeapon` + `PlayerAnimWeapon` | handness 7 token `dualfist` |

**Пробелы:** нет EditMode на **2368**, нет **MOrc sit + bh**, нет парсера **chargrp**.

---

## 7. Ограничения этого документа

- `LineageWarrior.u` не декомпилирован локально; индексы weapon anim подтверждены Fineage-кодом (`LineageWarriorAnimAlias.cs:13`) и `Engine.u` `WeaponType`.
- Сравнение «пиксель в пиксель» с retail client не выполнялось в этом research PR — только структурное сопоставление и воспроизводимые статические проверки.

---

*Документ подготовлен в ветке `cursor/research-2424-character-paperdoll` ([agent 1], #2424).*