# Interlude: скорость передвижения, шаг (stride) и синхронизация шагов по всем 14 расам (#2527)

Исследование и карта исходников оригинала Lineage 2 Interlude для [#2527](https://github.com/FioraSolutions/Fineage/issues/2527).

**Источники оригинала (верифицированы напрямую из распакованных/дешифрованных файлов Interlude):**

| Слой | Исходник |
|------|----------|
| UE2 `LineageWarrior.u` | Дешифрованный пакет `LineageWarrior.u` (`LineagePawn` + 14 подклассов рас `MFighter`..`FDarkElf`, `defaultproperties` и байткод `AnimateRunning`/`AnimateWalking`/`PlayMoving`) |
| UE2 `lineagewarrior.int` | Дешифрованный `Lineage2Ver111` (XOR `0xAC`): 14 секций `[MFighter]`..`[FDwarf]` (`WalkAnimName[0..7]`, `RunAnimName[0..7]`, `SitAnimRate`, `StandAnimRate`) |
| UE2 `Engine.u` | `Pawn.uc` (`GroundSpeed`, `WalkingPct`, `WalkAnimRate[8]`, `RunAnimRate[8]`, `NonAttackSpeedRate`), `AnimNotify_Sound.uc` (`L2PawnSoundType`, `Default/Grass/Water Walk/Run Sound[3]`), `StaticMeshActor.uc` (`StepSound_1..3`), `PhysicsVolume.uc` (`StepSoundID`) |
| UE2 `Engine.dll` | Экспорты `APawn::UpdateMovementAnimation(float)`, `APawn::GetWalkAnimRate()`, `APawn::GetRunAnimRate()`, `UAnimNotify_Sound::Notify`, `UAnimNotify_Sound::GetSound`, `UAnimNotify_Sound::PostLoad` |
| UE2 `.ukx` / `.psa` | Дамп `l2-unity/Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv` (`frame_count`, `rate`, `AnimNotify_Sound` timestamps, `random`) + `l2-unity/Assets/Resources/Data/Animations/locomotion_strides.json` |
| Сервер (`Fineage-Backend` / Mobius Interlude) | Шаблоны классов (`runSpeed`, `walkSpeed` в `Fineage-Backend/data/`), пакеты `UserInfo` / `CharInfo` / `NpcInfo` |

---

## 1. Сервер → Клиент: базовые скорости по расам/архетипам

В оригинальном Mobius Interlude / `Fineage-Backend` базовые скорости (`UU/s`) заданы в шаблонах классов:

| Раса / архетип | Тела клиента | `baseRunSpeed` (UU/s) | `baseWalkSpeed` (UU/s) | `Run` в м/с (`×0.0189`) | `Walk` в м/с (`×0.0189`) |
|----------------|--------------|----------------------:|-----------------------:|------------------------:|-------------------------:|
| Human Fighter | `MFighter`, `FFighter` | 115 | 80 | 2.174 | 1.512 |
| Human Mystic | `MMagic`, `FMagic` | 120 | 78 | 2.268 | 1.474 |
| Elven Fighter | `MElf`, `FElf` | 125 | 90 | 2.362 | 1.701 |
| Elven Mystic | `MElf`, `FElf` | 122 | 85 | 2.306 | 1.607 |
| Dark Elf (Fighter/Mystic) | `MDarkElf`, `FDarkElf` | 122 | 85 | 2.306 | 1.607 |
| Orc Fighter | `MOrc`, `FOrc` | 117 | 70 | 2.211 | 1.323 |
| Orc Mystic | `MShaman`, `FShaman` | 121 | 70 | 2.287 | 1.323 |
| Dwarf Fighter | `MDwarf`, `FDwarf` | 115 | 80 | 2.174 | 1.512 |

- В оригинальном L2-протоколе `UserInfo` / `CharInfo` / `NpcInfo` передают базовые `runSpeed` / `walkSpeed` и отдельный `moveSpeedMultiplier` (Wind Walk, Dash, Song of Wind, Slow, перевес).
- В `Fineage.Protocol` (`Messages.Lobby.cs`, `Messages.Presence.cs`) сервер передаёт уже умноженные **live** `RunSpeed` и `WalkSpeed` (без отдельного поля `moveSpeedMultiplier`).

---

## 2. Оригинальный UE2 Interlude: формула `AnimRate` и триггеры шагов

### 2.1. `LineageWarrior.u` (`defaultproperties` всех 14 рас)

Извлечено напрямую из бинарного пакета `LineageWarrior.u`:

- `Class LineagePawn extends Pawn`:
  - `BaseMovementRate = 120.0`
  - `AirSpeed = 120.0`
- **Все 14 подклассов игроков** (`MFighter`, `FFighter`, `MMagic`, `FMagic`, `MElf`, `FElf`, `MDarkElf`, `FDarkElf`, `MOrc`, `FOrc`, `MShaman`, `FShaman`, `MDwarf`, `FDwarf`):
  - `GroundSpeed = 120.0`
  - `GroundMinSpeed = 80.0`
  - `WalkingPct = 0.4` → **эталонная скорость ходьбы `BaseMovementRate × WalkingPct = 120.0 × 0.4 = 48.0 UU/s`**.
- В `lineagewarrior.int` для всех 14 рас переопределены только `SitAnimRate` и `StandAnimRate`; `WalkAnimRate[8]` и `RunAnimRate[8]` не переопределены (дефолт `1.0`).
- `LineagePawn.AnimateRunning` / `AnimateWalking` заполняют `MovementAnims[0..3]` именами `GetRunAnimName()` / `GetWalkAnimName()`, после чего нативный `APawn::UpdateMovementAnimation(float DeltaSeconds)` в `Engine.dll` масштабирует скорость цикла:
  - **Run:** `PlayAnimRate = Velocity2D / BaseMovementRate` (`liveRunUU / 120.0`)
  - **Walk:** `PlayAnimRate = Velocity2D / (BaseMovementRate * WalkingPct)` (`liveWalkUU / 48.0`)

В Unity клипы хранятся с `sampleRate` импортёра (обычно 24 fps), отличным от `ukx.rate`, поэтому итоговый параметр `Animator` (`run_speed` / `walk_speed`):

```text
animatorSpeed = (liveSpeed / authoredSpeed) * (unityClipLength / (ukxFrameCount / ukxRate))
```

### 2.2. Триггеры звуков шагов (`AnimNotify_Sound.uc`)

- В оригинальном Interlude шаги **не** запускаются процедурным таймером — они запечены как `AnimNotify_Sound` прямо в `.ukx` клипах `Run_*` и `Walk_*` (по 2 шага на цикл для всех 14 рас × 6 типов оружия = 336 нотифаев).
- У пользовательских клипов `Sound = None`, а звук выбирает нативный `UAnimNotify_Sound::GetSound(PMoveType, L2PawnSoundType)` из массивов `Default/Grass/Water Walk/Run Sound[3]`, заполняемых в `PostLoad()`. В Fineage канонические массивы подставляются один раз при загрузке в `AnimNotifyTable.ApplyStandardStepArrays`.
- Определение поверхности: `SurfaceDetector` (рейкаст вниз по `GroundMask`) → `AnimNotifySurfaceTagPolicy` (`Default` / `Grass` / `Water`).
- **Важная особенность `.ukx`:** во всех 84 клипах `Run_*` игроков на **том же самом timestamp**, что и 1-й шаг (`random=100`), стоит второй `AnimNotify_Sound` — дыхание `*_Breath_1/2` (`surface_step=0`, **`random=5`**).

---

## 3. Полная таблица всех 14 рас (`Run_Hand` и `Walk_Hand`)

### 3.1. Бег (`Run_Hand_<Race>`)

| Раса | `ukx` Frames | `ukx` Rate (fps) | Цикл (с) | Шаг (stride, м) | Нативн. скорость клипа (UU/s) | Сервер Run (UU/s) | Ratio (старый `1.0`) | Ratio (`live / 120`) | Шаги (`AnimNotify_Sound` time) + Breath |
|------|-------------:|-----------------:|---------:|----------------:|------------------------------:|------------------:|---------------------:|---------------------:|----------------------------------------|
| `MFighter` | 13 | 15.0 | 0.867 | 1.044 | 63.2 | 115 | 1.000 | 0.958 | `0.154` (+Breath `r=5`), `0.615` |
| `FFighter` | 12 | 15.0 | 0.800 | 1.032 | 67.7 | 115 | 1.000 | 0.958 | `0.183` (+Breath `r=5`), `0.658` |
| `MMagic` | 10* | 12.0* | 0.833 | 0.964 | 60.7 | 120 | 1.000 | 1.000 | `0.190` (+Breath `r=5`), `0.650` |
| `FMagic` | 10 | 12.0 | 0.833 | 1.012 | 63.7 | 120 | 1.000 | 1.000 | `0.200` (+Breath `r=5`), `0.650` |
| `MElf` | 12 | 15.0 | 0.800 | 1.083 | 71.1 | 125 | 1.000 | 1.042 | `0.167` (+Breath `r=5`), `0.633` |
| `FElf` | 18 | 20.0 | 0.900 | 1.030 | 60.1 | 125 | 1.000 | 1.042 | `0.189` (+Breath `r=5`), `0.661` |
| `MDarkElf` | 16 | 24.0 | 0.667 | 0.805 | 63.4 | 122 | 1.000 | 1.017 | `0.281` (+Breath `r=5`), `0.762` |
| `FDarkElf` | 16 | 24.0 | 0.667 | 1.050 | 82.7 | 122 | 1.000 | 1.017 | `0.194` (+Breath `r=5`), `0.663` |
| `MOrc` | 20 | 20.0 | 1.000 | 1.075 | 56.5 | 117 | 1.000 | 0.975 | `0.165` (+Breath `r=5`), `0.620` |
| `FOrc` | 20 | 20.0 | 1.000 | 1.132 | 59.4 | 117 | 1.000 | 0.975 | `0.165` (+Breath `r=5`), `0.615` |
| `MShaman` | 24 | 24.0 | 1.000 | 1.249 | 65.6 | 121 | 1.000 | 1.008 | `0.142` (+Breath `r=5`), `0.608` |
| `FShaman` | 20 | 24.0 | 0.833 | 1.027 | 64.7 | 121 | 1.000 | 1.008 | `0.230` (+Breath `r=5`), `0.700` |
| `MDwarf` | 11 | 15.0 | 0.733 | 0.532 | 38.1 | 115 | 1.000 | 0.958 | `0.182` (+Breath `r=5`), `0.636` |
| `FDwarf` | 11 | 15.0 | 0.733 | 0.776 | 55.6 | 115 | 1.000 | 0.958 | `0.173` (+Breath `r=5`), `0.627` |

> *Примечание по `MMagic` (`Run_*`): `Run_Hand`, `Run_1HS`, `Run_Bow` имеют `10 frames @ 12 fps` (`unityClipLength = 0.4167 s`), а `Run_2HS`, `Run_Dual`, `Run_Pole` — `20 frames @ 24 fps` (`unityClipLength = 0.8333 s`). Официальный цикл у обоих `0.8333 s`, но `importScale` отличается ровно в **2×** (`0.50` vs `1.00`).*

### 3.2. Ходьба (`Walk_Hand_<Race>`)

| Раса | `ukx` Frames | `ukx` Rate (fps) | Цикл (с) | Шаг (stride, м) | Нативн. скорость клипа (UU/s) | Сервер Walk (UU/s) | Ratio (старый `1.0`) | Ratio (`live / 48`) | Шаги (`AnimNotify_Sound` time) |
|------|-------------:|-----------------:|---------:|----------------:|------------------------------:|-------------------:|---------------------:|--------------------:|-------------------------------|
| `MFighter` | 12 | 15.0 | 0.800 | 0.811 | 53.2 | 80 | 1.000 | **1.667** | `0.208`, `0.667` |
| `FFighter` | 11 | 15.0 | 0.733 | 0.852 | 61.0 | 80 | 1.000 | **1.667** | `0.109`, `0.564` |
| `MMagic` | 12 | 15.0 | 0.800 | 0.778 | 51.1 | 78 | 1.000 | **1.625** | `0.133`, `0.592` |
| `FMagic` | 23 | 30.0 | 0.767 | 0.803 | 55.0 | 78 | 1.000 | **1.625** | `0.118`, `0.573` |
| `MElf` | 12 | 15.0 | 0.800 | 0.882 | 57.9 | 90 | 1.000 | **1.875** | `0.125`, `0.583` |
| `FElf` | 11 | 15.0 | 0.733 | 0.810 | 58.0 | 90 | 1.000 | **1.875** | `0.091`, `0.545` |
| `MDarkElf` | 10 | 12.0 | 0.833 | 0.832 | 52.4 | 85 | 1.000 | **1.771** | `0.190`, `0.640` |
| `FDarkElf` | 19 | 24.0 | 0.792 | 0.868 | 57.6 | 85 | 1.000 | **1.771** | `0.068`, `0.542` |
| `MOrc` | 13 | 15.0 | 0.867 | 0.906 | 54.9 | 70 | 1.000 | **1.458** | `0.085`, `0.554` |
| `FOrc` | 13 | 15.0 | 0.867 | 0.960 | 58.1 | 70 | 1.000 | **1.458** | `0.123`, `0.585` |
| `MShaman` | 13 | 15.0 | 0.867 | 0.916 | 55.5 | 70 | 1.000 | **1.458** | `0.085`, `0.562` |
| `FShaman` | 13 | 15.0 | 0.867 | 0.912 | 55.2 | 70 | 1.000 | **1.458** | `0.062`, `0.515` |
| `MDwarf` | 7 | 10.0 | 0.700 | 0.525 | 39.4 | 80 | 1.000 | **1.667** | `0.157`, `0.586` |
| `FDwarf` | 14 | 20.0 | 0.700 | 0.596 | 44.7 | 80 | 1.000 | **1.667** | `0.114`, `0.586` |

Обратите внимание: `48.0 UU/s` (`BaseMovementRate * WalkingPct`) практически совпадает с реальной костной скоростью ходьбы всех 14 рас (`39.4–61.0 UU/s`, медиана `54.9 UU/s`).

---

## 4. Gap-анализ и системные исправления (#2527)

| # | Проблема в Fineage | Корневая причина | Системный фикс |
|---|---|---|---|
| 1 | Ходьба на всех 14 расах проигрывалась в **1.46×–1.88× медленнее** реального шага; при спавне/входе в AOI под бафом (Wind Walk/Dash) бафнутая скорость запекалась в `BaseRunSpeed` и ломала `speedRatio` | `Entity.Locomotion.Helpers.AuthoredSpeedMeters` подставлял `Stats.BaseRunSpeed` / `Stats.BaseWalkingSpeed` (live-скорость при спавне) вместо констант `LineageWarrior.u` (`BaseMovementRate = 120`, `WalkingPct = 0.4` → `48 UU/s`) | Добавлены константы `LocomotionGait.InterludePlayerBaseRunSpeedUu = 120f` и `InterludePlayerBaseWalkSpeedUu = 48f`; `Entity.Locomotion.Helpers.AuthoredSpeedMeters` использует их для `PlayerEntity`/`UserEntity` (сохраняя fail-loud `0` до прихода пакета и `BaseRunSpeed`/`BaseWalkingSpeed` для NPC/мобов) |
| 2 | 1-й шаг на беге пропадал в 95% случаев при просадке кадра или быстром беге («хромающий» ритм шагов) | В `AnimNotifyPlayback.FireRange` при `latestOnly` (`span > oneFrame`) нотифай дыхания `*_Breath_*` (`random=5`, `SurfaceStep=false`) на том же timestamp перезаписывал 1-й шаг (`random=100`, `SurfaceStep=true`) | `AnimNotifyPlaybackWindow.ShouldReplaceChosenSound`: при равном timestamp гарантированный `SurfaceStep` (и более высокий `Random`) никогда не затирается `Breath` |
| 3 | После снятия/смены оружия (особенно у `MMagic`: `2HS`/`Dual`/`Pole` `0.8333s` ↔ `Hand`/`1HS`/`Bow` `0.4167s`) и у удалённых игроков `run_speed`/`walk_speed` оставался от прошлого клипа (бег в **2×** или **0.5×**) | `Entity.Gear.Helpers.OnWeaponUnequipped` был пустым, а `OnWeaponEquipped` обновлял только `PlayerEntity` | Оба обработчика (`OnWeaponEquipped` и `OnWeaponUnequipped`) обновляют locomotion-скорости для `PlayerEntity` и `UserEntity` |
