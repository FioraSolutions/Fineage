# Interlude: эффекты, светяшки и LineageEffect — карта исходников (#2427)

Исследование для [#2427](https://github.com/FioraSolutions/Fineage/issues/2427). Стиль и формат согласованы с [#2426](Docs/architecture/interlude-npc-animation-map.md).

**Источники оригинала (цитируемые):**

| Слой | Путь на Mac |
|------|-------------|
| UE2 `Engine.u` — `Emitter`, `ParticleEmitter`, подтипы | `~/Projects/Fineage-ref-extracted/scripts/Engine.u/*.uc` |
| `LineageEffect.u` — классы скиллов / предметов / мира | `~/Projects/Fineage-ref-extracted/scripts/lineageeffect.u/` (+ lossless `.uc` через `tools/interlude-extract/write_lineageeffect_uc.py`) |
| Полные `Begin Object` блоки (UScriptDump их теряет) | `l2-unity/Assets/Resources/Data/Effects/**/<class>.uc` (бейк из lossless JSON) |
| `skill.usk` — `SkillVisualEffect` / `LocateEffect` | `l2-unity/docs/interlude-ref/skills/skill-effect-placement.tsv`, `skills/gap-report.md` |
| `skillgrp.dat` (UI / cast meta, **не** визуал) | `~/Projects/Fineage-ref-extracted/dat/tsv/skillgrp.tsv`, `tools/interlude-extract/ddf/Interlude/skillgrp.ddf:8-26` |
| `weapongrp.dat` — mesh enchant + hero `effA`/`effB` | `~/Projects/Fineage-ref-extracted/dat/tsv/weapongrp.tsv`, `weapongrp.ddf:58-65` |
| Карта мира — акторы `Emitter` в `.unr` | `l2-unity/docs/interlude-ref/world/official-world-emitters-report.md`; бинарный `Env.int` — `~/Projects/l2-ref/interlude/Lineage II/system/Env.int` (свойства читаются через `export_client_packages.sh`, см. `tools/interlude-extract/README.md:37-44`) |
| Каталоги / gap | `l2-unity/docs/interlude-ref/README.md`, `skills/gap-report.md`, `world/gap-report.md` |

**Fineage:** runtime — `l2-unity/Assets/Scripts/Rendering/Effects/`, `Controller/EntityAction/SkillVisual*.cs`, `Effects/OfficialWorldEmitterPlayback.cs`; editor bake — `l2-unity/Assets/Editor/L2EffectGenerator/`; домен — `Fineage.Domain` (`EnchantGlow`, `L2WorldExportClassifier`); `tools/l2-effect/`, `tools/interlude-extract/`.

---

## 1. Конвейер данных (высокий уровень)

```mermaid
flowchart TB
  subgraph orig [Interlude client]
    LE[lineageeffect.u classes]
    ENG[Engine.u Emitter hierarchy]
    USK[skill.usk LocateEffect]
    DAT[weapongrp / item hit FX]
    UNR[.unr / Env Emitter actors]
    LE --> ENG
    USK --> LE
    DAT --> LE
    UNR --> LE
  end
  subgraph tools [Fineage extract / bake]
    JSON[export_package_properties JSON]
    WUC[write_lineageeffect_uc.py]
    L2EG[L2EffectGenerator]
    OW[official-world-emitters.json.gz]
    JSON --> WUC
    WUC --> L2EG
    UNR --> OW
  end
  subgraph unity [Fineage Unity runtime]
    SVC[SkillVisualCatalog + Playback]
    CEV2[CompositeEffectV2 + ParticleStreamDriver V2]
    OWP[OfficialWorldEmitterPlayback]
    GLOW[ItemEnchantGlowView + EnchantGlow]
    L2EG --> CEV2
    USK --> SVC
    SVC --> CEV2
    OW --> OWP
    DAT --> GLOW
  end
```

---

## 2. UE2 Emitters (`Engine.u`)

### 2.1. Иерархия и жизненный цикл корневого `Emitter`

| Класс | Наследование | Назначение |
|-------|--------------|------------|
| `Emitter` | `Actor` | Контейнер потоков, глобальный спин/звук/свет, `AutoDestroy` / `AutoReset` |
| `ParticleEmitter` | `Object` | Абстрактный поток: спавн, кривые, blend, координаты |
| `SpriteEmitter` | `ParticleEmitter` | Billboard / subdivision atlas |
| `MeshEmitter` | `ParticleEmitter` | `StaticMesh` частицы |
| `BeamEmitter` | `ParticleEmitter` | Луч, шум, ветвление |
| `SparkEmitter` | `ParticleEmitter` | Сегментированные «искры» |
| `VertMeshEmitter` | `ParticleEmitter` | Кадры `VertMesh` |
| `NProjectile` / `NSkillProjectile` | `Emitter` | Летающий снаряд с `Speed` / `AccSpeed` |

Корневой актор (`Emitter.uc:5-57`):

- `Emitters[]` — inline-массив потоков (`Emitter.uc:5`).
- `AutoDestroy`, `AutoReset`, `TimeTillResetRange` — перезапуск эффекта (`Emitter.uc:6-10`).
- `bRotEmitter`, `RotPerSecond` — вращение всего актора (`Emitter.uc:13-14`).
- `SpawnSound[]`, радиус/громкость — звук при появлении (`Emitter.uc:17-22`).
- `bSetSizeScale`, native `SetSizeScale` — глобальный масштаб (`Emitter.uc:57-63`).
- `bUseLight` / `EmitterLight`, `bUseQuake` — свет и тряска (`Emitter.uc:36-54`).

Нативный цикл частицы: `UParticleEmitter::SpawnParticle` (`ParticleEmitter.uc:335-336`), поля времени жизни — `LifetimeRange`, `InitialDelayRange` (`ParticleEmitter.uc:285-286`), респавн — `RespawnDeadParticles` (`ParticleEmitter.uc:207`).

### 2.2. Кривые цвета / размера / альфы и blend

Структуры кривых (`ParticleEmitter.uc:106-128`):

- `ParticleColorScale` — `RelativeTime` + `Color` (`ParticleEmitter.uc:118-122`).
- `ParticleTimeScale` — размер vs время (`ParticleEmitter.uc:106-110`).
- `ParticleVelocityScale` — скорость vs время (`ParticleEmitter.uc:124-128`).

Флаги и данные (`ParticleEmitter.uc:181-192`, `252-256`, `267-300`):

| Свойство | Строка (Engine.u) | Смысл |
|----------|-------------------|--------|
| `UseColorScale`, `ColorScale[]`, `ColorScaleRepeats` | 181-183, 184 | Градиент цвета по lifetime |
| `ColorMultiplierRange`, `Opacity` | 184-186 | Мультипликатор RGB и базовая альфа |
| `FadeIn` / `FadeOut`, `FadeInEndTime`, `FadeOutStartTime` | 189-192 | Кривые затухания |
| `UseSizeScale`, `SizeScale[]`, `StartSizeRange` | 252-256 | Масштаб частицы |
| `VelocityScale[]`, `Acceleration` | 168, 298-300 | Ускорение и скорость по времени |
| `DrawStyle` (`EParticleDrawStyle`) | 272 | PTDS: Regular, AlphaBlend, Modulated, Translucent, … (`ParticleEmitter.uc:28-36`) |
| `EBlendMode` на материале | 6-26 | Modulate / Add / … (отдельно от DrawStyle) |

Пример authored кривых в retail Might (`m_u004_a.uc` в репозитории):

```5:37:l2-unity/Assets/Resources/Data/Effects/might/wh_might_ca/m_u004_a.uc
     Begin Object Class=MeshEmitter Name=MeshEmitter9
         ...
         ColorScale(0)=(Color=(B=255,G=255,R=255,A=255))
         SizeScale(0)=(RelativeSize=0.800000)
         ...
         DrawStyle=PTDS_Brighten
         LifetimeRange=(Min=4.500000,Max=4.500000)
```

**Примечание:** дамп UScriptDump в `Fineage-ref-extracted/scripts/lineageeffect.u/m_u004_a.uc:5` помечает `Emitters=/* Array type was not detected. */` — для карты полей опираться на lossless `.uc` в `Assets/Resources/Data/Effects/` (`tools/interlude-extract/README.md:28-30`).

### 2.3. Координаты, кость, trailer (крепление к pawn)

| Механизм | Оригинал | Строки |
|----------|----------|--------|
| Система координат частиц | `EParticleCoordinateSystem` — Independent / Relative / Absolute / … | `ParticleEmitter.uc:39-46`, поле `CoordinateSystem` :194 |
| Кость скелета | `UseSkeletalLocationAs`, `SkeletalMeshActor`, `RelativeBoneIndexRange` | `ParticleEmitter.uc:257-261` |
| Привязка актора к базе | `Actor.Base`, `SetBase`, флаги `bTrailerPrePivot`, `bTrailerSameRotation` | `Actor.uc:390`, `692-693`, `427-428` |
| Физика «трейлера» на эффекте | `Physics=PHYS_Trailer`, `bTrailerPrePivot` на классе | `m_u004_a.uc:110-114` |

Skill `LocateEffect` задаёт attach (bone / trail / cylinder), не UE2 `SetBase` напрямую — см. §3.1.

### 2.4. Подтипы потоков (поля, специфичные для Fineage)

**SpriteEmitter** (`SpriteEmitter.uc:17-22`): `UseDirectionAs`, `ProjectionNormal`, refraction — billboard ориентация.

**MeshEmitter** (`MeshEmitter.uc:5-9`): `StaticMesh`, `UseMeshBlendMode`, `RenderTwoSided`, `UseParticleColor`.

**BeamEmitter** (`BeamEmitter.uc:34-60`): `BeamDistanceRange`, `BeamEndPoints[]`, `DetermineEndPointBy`, LF/HF noise, `BranchEmitter`.

**SparkEmitter** (`SparkEmitter.uc:13-22`): `LineSegmentsRange`, `TimeBeforeVisibleRange`, сегментная геометрия — **в L2EffectGenerator не мапится** (нет упоминаний класса в `Assets/Editor/L2EffectGenerator/`).

**NProjectile / NSkillProjectile** (`NProjectile.uc:5-19`, `NSkillProjectile.uc:5-6`): полёт `Speed`, `AccSpeed`, трекинг `TargetActor`; скилл-проектайл добавляет `SkillID`, `HitRot`.

### 2.5. Таблица «поле UE2 → Fineage bake → runtime»

| Поле / API (оригинал) | Парсер / bake | Runtime V2 | Разрыв |
|----------------------|---------------|------------|--------|
| `MaxParticles`, `LifetimeRange`, `InitialDelayRange` | `L2EffectUcEmitterParser.cs` :17-41, :66-110 | `ParticleStreamDriver` lifecycle | OK для baked skills |
| `ColorScale`, `SizeScale`, `VelocityScale`, `RevolutionScale` | `L2EffectUcEmitterParser.cs` :53-63 | HLSL `L2Fx*` + driver | Часть edge-case (см. `L2_UC_TO_UNITY_AI_GUIDE.md`) |
| `DrawStyle` / PTDS | `UcEmitterDefinition.DrawStyle` :80, parser :401 | `L2EffectGeneratorMaterialConfigurator` | Не все PTDS пары покрыты тестами |
| `CoordinateSystem` | parser :406, `UcEmitterDefinition.ResolveRuntimeCoordinateSystem` :176-178 | Particle V2 | **P1:** Independent vs Relative на attach |
| `UseSkeletalLocationAs` / bone index | Частично через skill attach bone | `CompositePart` bone resolve | **P1:** не все world/weapon emitters |
| `BeamEmitter` noise / branch | parser `BeamEndPointsRegex` :65-66 | Dedicated beam shaders / ribbons | **P1:** branching редок, но есть в данных |
| `SparkEmitter` | — | — | **P2:** класс не поддержан |
| `TrailEmitter` / `RibbonEmitter` / `AirEmitter` | — | `L2RibbonEmitter` отдельный путь | Только где руками портировано |
| `VertMeshEmitter` | `L2EffectGeneratorPrefabBuilder.cs` :1131+ | Frame bank `L2VertMeshFrameBank.cs` | 39 world streams (`official-world-emitters-report.md:7`) |
| Collision / `UseCollision` | Не в типовом skill bake | — | **P2:** skill FX редко используют |

---

## 3. Скиллы и боевые VFX (`LineageEffect.u`, `skill.usk`)

### 3.1. Два слоя данных

| Источник | Что задаёт | Пример строки |
|----------|------------|---------------|
| `skillgrp.dat` | `hit_time`, `cast_range`, `ani_char`, icon — **не** класс эффекта | `skillgrp.ddf:15-17` |
| `skill.usk` | `SkillVisualEffect` → actions `SkillAction_LocateEffect` | `skill-effect-placement.tsv` (522 action rows, `gap-report.md:7-8`) |
| `LineageEffect.u` | Имя класса `el_wind_strike_ca`, `DrawScale`, `Speed`, массив `Emitters` | `m_u000_c.uc:3-16`, полный контент — baked `.uc` |

Цепочка разрешения в Fineage (`SkillVisualEffectDispatch.cs:4-46`):

1. `SkillVisualCatalog.Resolve(skillId, level)` — из skill.usk / skillgrp desc chain.
2. `SkillVisualPlayback.Play` → `CompositeEffectV2` prefab под `Resources/Data/Effects/`.
3. Cast / shot / explosion фазы из LocateEffect placement TSV.

### 3.2. Фазы: cast, projectile, hit, buff

Типовой магический цикл (Wind Strike, из `skills/gap-report.md:67-74`):

| Фаза | Класс LineageEffect | Особенности actor defaults |
|------|---------------------|----------------------------|
| casting | `el_wind_strike_ca` | `DrawScale=0.25`, attach trail, `b_relative_to_cylinder` |
| preshot / charge | `el_wind_strike_pr` | `b_use_character_rotation` |
| shot (projectile) | `el_wind_strike_fl` | `NSkillProjectile`: `Speed=1000`, `AccSpeed=3000`, `bDirectional` (`m_u000_c.uc:4-15`) |
| hit / explosion | `el_wind_strike_ta` | `on_target`, `bDirectional` |

Физический пример (Might buff) — три потока в одном `Emitter` (`m_u004_a.uc:5-108`): два `MeshEmitter` (support meshes) + `SpriteEmitter` с полярным спавном и subdivision текстуры.

Playback gaps (актуально на `skills/gap-report.md:12-31`):

| Фича retail | Статус Fineage | Приоритет |
|-------------|----------------|-----------|
| `b_size_scale` (масштаб с pawn) | Не реализовано — формула в packed `Engine.dll` | **P0** |
| `bDirectional` на стационарных частях | Флаг есть; yaw 90° только на снарядах | **P1** |
| `b_relative_to_cylinder` | Эвристика ≤5 UU (`gap-report.md:17`) | **P1** (верификация) |
| Channeling lifetime | `HitTime` из skillgrp (`gap-report.md:22`) | OK |
| `DrawScale`, `Rotation`, `RotPerSecond` на классе | Применяются (`gap-report.md:23-26`, `OfficialSkillVisualMotion.cs:4-8`) | OK с оговорками |
| `Speed` / `AccSpeed` | `ProjectileFlightTimeCalculator`, `ShotProjectilePart` | OK если нет `FlyingTime` override |

Полёт снаряда: retail `NProjectile` defaults `Speed`/`AccSpeed` (`NProjectile.uc:5-6`, `33-35`); Fineage — `CompositeEffectV2.Launch` + `ProjectileManager` / `HomeProjectileLauncher` (`ShotProjectilePart.Core.cs:12-68`).

### 3.3. Soulshots / spiritshots

| Слой | Оригинал | Fineage |
|------|----------|---------|
| Предмет / etc | `etcitem_type=soul_shot` (Mobius) | `AutoShotClientRules.cs:6-10` |
| Сеть | Auto-use пакеты | `RequestAutoSoulShot` / `AutoSoulShot` (`NetOpcode.cs:115-118`) |
| Визуал на оружии | Классы вида `it_soul_shot_d_ca` (`lineageeffect.u/it_soul_shot_d_ca.uc:1-9`) | Prefab pipeline + `EffectManager` registry |
| Разрешение префаба | Зависит от grade / hand / crystal (native) | `WeaponShotTable`, `WeaponShotSectionResolver` (`EffectManager.Play.Core.cs:75-80`) |
| Звук | `skillsound.uax` `soul_shot_shot` / `spirits_shot_cast` (`sound-catalog.tsv` в interlude-ref) | Skill / item audio tables |

**Разрыв:** логика shine на скиллбаре завязана на пакет `AutoSoulShot` (`SkillbarSlot.Visual.Core.cs:47-48`); визуал удара при `UseWeaponShot` идёт через `EffectManager`, но coverage по grade/style не сведён в один gap-report (см. `imported-missing/it_soul_shot_d_ca/`).

### 3.4. Таблица «skill visual → Fineage»

| Этап (file:line) | Fineage (file:line) | Разрыв |
|------------------|---------------------|--------|
| `skill.usk` LocateEffect | `SkillVisualCatalog` + TSV | 2 missing classes (`gap-report.md:46-47`) |
| `LineageEffect` class → `.uc` | `L2EffectGenerator` → prefab | Только skills с baked prefab |
| `SkillExecutor` cast | `SkillVisualEffectDispatch.PlayFromSkill` :19-26 | OK entry |
| Attach bone | `CompositePart.Helpers` лог missing bone | **P1:** alias bones |
| Projectile | `ShotProjectilePart` + `ProjectileManager` | **P1:** edge homing / `TargetActor` parity |

---

## 4. Светяшки: оружие, броня, герой, мир

### 4.1. Enchant glow оружия (+4 … +16)

**DAT `weapongrp`** (`weapongrp.ddf:58-65`, колонки TSV `rangeA`/`rangeB` + `junk1A`/`junk1B` — scale/offset):

- `rangeA` / `rangeB` — mesh `LineageEffectsStaticmeshes.*` для правой/левой руки (`weapongrp.tsv:1`, cols 53-54).
- Плавающие `junk1A[5]`, `junk1B[5]` — scale XYZ и offset XYZ для placement (`EnchantGlow.Placement.cs:71-78` читает через `InterludeOffsetAX`).

**Цвет по уровню:** в оригинале — отдельные материалы/меши + клиентская таблица intensities; Fineage держит authored table в `EnchantGlow.Levels.cs:8-37` (weapon vs armor intensity).

**Runtime** (`Gear.EnchantGlow.cs:5-55`, `ItemEnchantGlowView.cs:26-48`):

- Уровень с зоны: `appearance.WeaponEnchant`, `SlotEnchant[]` (`NetPaperdollApply`, `NetGearSession`).
- Placement из `WeapongrpTable.Lookup.cs:155-160` → `EnchantGlow.TryParseInterludeRow`.
- Шейдер `L2/Effects/EnchantGlow` — процедурное свечение, **не** retail mesh из `rangeA` если placement пустой.

| Аспект | Оригинал | Fineage | Разрыв |
|--------|----------|---------|--------|
| Mesh enchant halo | StaticMesh из weapongrp | Тот же mesh при `placement.Present` | **P1:** fallback shader без mesh |
| Цвет steps +4…+16 | Retail materials | `EnchantGlow.TryStyle` | **P2:** сверка с retail capture |
| Armor glow | Слабее / без отдельного mesh | `KindArmor` lower intensity (`EnchantGlow.Levels.cs:25-37`) | **P2:** нет per-slot mesh |
| Щит / left hand | `EnchantedLeft` | `PickHand` + leftEnchant (`Gear.EnchantGlow.cs:12-15`) | OK |

### 4.2. Hero weapons / aura

Hero row в `weapongrp` (`is_hero=1`, col 47):

- Пример: ids 6611–6613 → `LineageEffect.e_u092_a|b|c` + scale vector в `effA`/`effB` (`weapongrp.tsv` sample).
- Это **отдельные LineageEffect классы**, не enchant table.

Fineage: hero flag в `Weapongrp` парсится; визуал hero оружия — через обычный gear + effect class из grp, **нет** единого `HeroAuraController` в коде (поиск по runtime — только `is_hero` в DAT / UI strings).

**Разрыв P1:** связка `is_hero` → spawn `effA`/`effB` LineageEffect на equip (сейчас только enchant glow pipeline).

### 4.3. Мир: факелы, кристаллы, порталы, lobby env

Статистика retail (`official-world-emitters-report.md:3-7`):

- **4484** акторов `Emitter` на **70** картах; **973** уникальных классов.
- Дочерние потоки: Sprite 6366, Mesh 575, Beam 81, VertMesh 39.

Экспорт / runtime:

| Шаг | Оригинал | Fineage |
|-----|----------|---------|
| `.unr` actor dump | `export_client_packages.sh` (`README.md:37`) | JSON → `official-world-emitters.json.gz` |
| Bake prefab | Location / Rotation / DrawScale | `Resources/Data/Effects/world/<class>/` |
| Tile prefab | Emitter в level | **Не бейкается** — `L2WorldExportClassifier.cs:440-462` |
| Play | Native level spawn | `OfficialWorldEmitterPlayback.cs:5-100` — 3×3 тайла + `ActiveEnvMap` для lobby |

`Env.int` — бинарный пакет lobby; аналогичные emitters поднимаются через `EnsureEnv` (`OfficialWorldEmitterPlayback.cs:39-44`, `SceneLoader.Lifecycle.cs:51`).

**Разрывы:**

- **P0:** 13 акторов без resolved streams + `L2GameEvent` без значений (`official-world-emitters-report.md:14-35`) — нужен доэкспорт, не placeholder.
- **P1:** `WetTexture` refs логируются, не подменяются (`official-world-emitters-report.md:10`).
- **P2:** Event-driven emitters (день/ночь) — native, не в `.uc`.

### 4.4. Прочие «светяшки»

| Тип | Retail class / механизм | Fineage |
|-----|-------------------------|---------|
| Quest arrow | `LineageEffect.e_u088_a/b` (`QuestArrowEffect.cs:6-14`) | Shared LineageEffect pipeline |
| NPC quest glow | `Quest_NPC_001` (`ui-original/quests.md:120`) | Частично в каталоге |
| Stun stars | `LineageEffectsStaticmeshes.starz` (`EntityStunStars.cs:5-12`) | Custom mesh path |
| RB effect on NPC mesh | `npcgrp` `rb_effect_*` | `NpcDecoEffectsTable` (параллельный путь, см. npc-animation-map §2.4) |

---

## 5. Сводное сравнение парсеров и рендеров

### 5.1. Editor: `L2EffectUcEmitterParser` + `UcEmitterDefinition`

Файл: `l2-unity/Assets/Editor/L2EffectGenerator/Parse/L2EffectUcEmitterParser.cs`.

Поддерживает (regex / switch): класс потока, `MaxParticles`, lifetime/delay, текстуры/mesh, color/size/velocity/revolution scales, beam endpoints, `DrawStyle`, `CoordinateSystem`, mesh flags, spin, subdivision, и др. (`UcEmitterDefinition.cs:59-120`).

**Не покрыто или частично:** Spark/Trail/Air как first-class; полный `EBlendMode`; collision planes; weather ranges (`LevelOfWeather`, `WeatherEffect` — `ParticleEmitter.uc:198-203`); particle-projectors.

### 5.2. Runtime V2

| Компонент | Роль |
|-----------|------|
| `CompositeEffectV2` | Скилл-композит, фазы, launch |
| `ParticleStreamDriver` | UE2-like particle tick V2 |
| `L2RibbonEmitter` | Ленты / trail-special case |
| `L2FxCompositor` | PTDS blend ordering с mesh effects |
| `OfficialWorldEmitterPlayback` | Мировые prefab из таблицы |

### 5.3. Tools

| Tool | Назначение |
|------|------------|
| `tools/interlude-extract/write_lineageeffect_uc.py` | Lossless `.uc` с Emitters[] |
| `tools/interlude-extract/build_skill_effect_placement.py` | TSV + gap-report |
| `tools/interlude-extract/write_official_world_emitters.py` | World JSON + world `.uc` |
| `tools/l2-effect/UeDecompile/Program.cs` | UE decompile helper (emitter class names) |
| `tools/client-domain.Tests/LobbyWorldExportClassificationTests.cs` | Классификация world actors |

---

## 6. План закрытия разрывов (корневые пайплайны)

### P0

1. **`b_size_scale` в skill visual playback** — расширить `SkillVisualPlayback` / `CompositePart` единым механизмом масштаба от pawn (требует reverse `Notify()` или instrumented retail capture); не per-skill множители (`skills/gap-report.md:48-49`).
2. **World emitters без streams** — прогнать lossless dump на 13 карт из `official-world-emitters-report.md`; чинить `write_official_world_emitters.py` / JSON, не ручные prefab в сцене.
3. **Единый реестр «класс LineageEffect → prefab»** — закрыть `skill-visual-missing-assets.tsv` и hero `effA` spawn на equip через тот же `SkillVisualCatalog` / gear hook, что и скиллы.

### P1

4. **CoordinateSystem + attach** — одна политика Relative/Independent для skill attach и world emitters (`L2ParticleCoordinateSystemUtil`).
5. **`bDirectional` на non-projectile частях** — после дампа оси Notify или A/B с retail video; до тех пор не invent 90° yaw на все флаги (`gap-report.md:27`).
6. **Enchant glow: обязательный retail mesh** — если `rangeA` задан в weapongrp, логировать ошибку при отсутствии mesh prefab, не silent shader-only (`ItemEnchantGlowView.ApplyWeapon`).
7. **Soulshot / spiritshot matrix** — таблица grade × weapon type × `it_soul_shot_*` с EditMode smoke на `WeaponShotTable.ResolvePrefab`.

### P2

8. **SparkEmitter / rare UE2 subclasses** — либо generic fallback с явным логом «unsupported stream», либо port по счётчику из world report.
9. **VertMeshEmitter** — 39 world + skill rows; автотест subdiv frame vs `L2VertMeshFrameBank`.
10. **Hero / RB / deco** — свести `NpcDecoEffects`, hero `effB`, `rb_effect` в один `DecoEffectPlayback` поверх LineageEffect.

---

## 7. Автоматические гарды (предложение)

| Guard | Тип | Что проверяет |
|-------|-----|----------------|
| `LineageEffectUcEmitterFieldCoverageTests` | `tools/client-domain.Tests` | Каждый ключ в lossless sample `.uc` парсится `L2EffectUcEmitterParser` или в documented ignore set |
| `SkillVisualGapRegistryTests` | client-domain | Все классы из `skill-effect-placement.tsv` имеют prefab **или** запись в missing-assets TSV |
| `EnchantGlowWeapongrpRoundTripTests` | client-domain | Строка `weapongrp` → `EnchantGlow.TryParseInterludeRow` → те же scale/offset/mesh |
| `EnchantGlowLevelTableTests` | client-domain | Монотонность level 4–16 weapon/armor; `EnchantGlow.Cap` границы |
| `OfficialWorldEmitterEditModeTests` (расширить) | EditMode | Уже есть загрузка JSON (`OfficialWorldEmitterEditModeTests.cs:23-48`); добавить: каждый map из report имеет ≥1 emitter, prefab resolves |
| `ParticleStreamDriverDrawStyleTests` | EditMode | Для эталонных `m_u004_a` / `el_wind_strike_*` PTDS материала совпадает с `.uc` DrawStyle |
| `VertMeshEmitterWorldStreamTests` | EditMode | Каждый world class с VertMeshEmitter из report — prefab non-null |
| Source scanner: `SparkEmitter` in baked Effects | full CI | Запрет silent drop: любой `.uc` с SparkEmitter должен флагаться в build log |

---

## 8. Главные выводы

1. **Два источника правды по VFX:** `skill.usk` (когда/куда) и `LineageEffect.u` (как рисовать); `skillgrp.dat` задаёт тайминг каста, но не класс эффекта (`skillgrp.ddf:15-17`).
2. **Emitters[] в ref UScriptDump неполон** — production `.uc` и bake-пайплайн обязательны (`tools/interlude-extract/README.md:28-30`).
3. **Runtime skill FX зрелый на Composite V2**, но retail gaps сосредоточены в **pawn-relative scale**, **directional attach**, и **2–3 missing classes** — не в отсутствии парсера кривых.
4. **Enchant glow** отделён от **hero LineageEffect** (`effA`/`effB`); weapongrp placement парсится, цвет — таблица в коде, не из DAT.
5. **Мир** — 4484 emitters вынесены в `OfficialWorldEmitterPlayback`, не в terrain prefab (`L2WorldExportClassifier.cs:440-443`); lobby через `Env.int` / `ActiveEnvMap`.
6. **SparkEmitter и collision/weather** — системные дыры: не блокируют основной combat loop, но объясняют «пустые» торches на части карт.

---

*Документ: research only, код runtime не менялся. Issue: #2427.*