# Карта исходников: UE2-материалы, текстуры зданий, StaticMesh и BSP

Исследование для [#2425](https://github.com/FioraSolutions/Fineage/issues/2425). Сравнение retail Interlude (декомпил `Fineage-ref-extracted`, пайплайн `tools/interlude-extract`) с рантаймом и bake Fineage (`l2-unity/`).

**Источники правды**

| Слой | Путь |
|------|------|
| Классы UE2 (`Engine.u`) | `Fineage-ref-extracted/scripts/Engine.u/*.uc` |
| Пропсы материалов в репо | `l2-unity/Assets/Resources/Data/{Textures,SysTextures,StaticMeshes}/**/*.props.txt` |
| Единый eval/apply | `L2Ue2MaterialChain` → `L2Ue2MaterialApply` |
| Устаревшая классификация (bake/editor) | `L2Ue2ShaderProps` + `L2InterludeMaterialBinder` |
| BSP флаги | `L2MetaDataUtils.ParsePolyFlags` / `L2BspPolyFlags` |
| Инвентарь дублей | `Docs/architecture/duplicate-paths.md` |

---

## 1. Иерархия материалов UE2 (`Engine.u`)

### 1.1 Дерево классов (оригинал)

```
Material
├── Modifier                    — Fineage-ref-extracted/scripts/Engine.u/Modifier.uc:1
│   ├── FinalBlend
│   ├── ColorModifier, OpacityModifier, GlowModifier, MaterialSequence, MaterialSwitch, L2ColorModifier
│   └── TexModifier             — TexPanner, TexOscillator, TexScaler, TexRotator, TexEnvMap, …
├── Combiner                    — отдельная ветка Material, не Modifier
└── RenderedMaterial
    ├── Shader, BumpShader, TerrainMaterial, ParticleMaterial, VertexColor, …
    ├── BitmapMaterial → Texture (лист: пиксели)
    └── ConstantMaterial → ConstantColor, FadeColor
```

`AlphaTest`, `TwoSided`, `OutputBlending`, слоты `Opacity` / `Specular` / `SelfIllumination` — **поля класса `Shader`**, отдельных классов `AlphaTest` / `Opacity` в Interlude `Engine.u` нет (есть `OpacityModifier` как обёртка над дочерним материалом).

### 1.2 Таблица: тип / поле UE2 → Fineage → разрыв

| Тип / поле в оригинале (`Fineage-ref-extracted` file:line) | Как в Fineage (file:line) | Разрыв / класс багов |
|---|---|---|
| **`Shader.EOutputBlending` + слоты** (`Shader.uc:7-34`) | Парсинг слотов и `OutputBlending` в `L2Ue2MaterialChain` (`ShaderProps`, `AssignShaderSlot`, `ApplyBlend` ~1119+) | Слоты `NormalMap`, `BumpOffset*`, L2-расширения (`HeightMap`, `*Mask` в `ShaderProps` 151-155) → `FlagUnexecutedShader` (1085-1103): **ошибка в eval**, не рендер |
| **`Shader.AlphaTest` / `AlphaRef`** (`Shader.uc:33-34`) | `L2Ue2MaterialChain.Eval` + пороги в `L2Ue2MaterialApply` (`AlphaClipThresholdProperties` 23-28) | Дублирующая эвристика в `L2Ue2ShaderProps.Analyze` (47-51) без полного chain |
| **`Shader.TwoSided` vs `TreatAsTwoSided`** (`Shader.uc:27,31`; комментарий в chain 105-109) | Cull: `TwoSided`; lighting: `TreatAsTwoSidedProperty` в Apply | OK в chain; binder/SpeedTree всё ещё путают `_TwoSided` (см. `duplicate-paths.md` §2) |
| **`Shader.ZWrite`** (`Shader.uc:32`) | `Eval.HasZWrite` / `ZWrite`; queue в `RenderQueueFor` **не** зависит от ZWrite (42-48 Apply) | Эффекты: authored `ZWrite` на mesh material игнорируется (`material-ops-gap.md` 99) |
| **`Shader.ModulateStaticLighting2X` / `ModulateSpecular2X` / `PerformLightingOnSpecularPass`** (`Shader.uc:29-30`) | Apply → `_Modulate2X`, `_ModulateSpecular2X`, `_LightSpecular` | Specular **pass** из env-map слота не строится (см. TexEnvMap ниже) |
| **`Combiner.*`** (`Combiner.uc:7-35`) | `ReadCombiner`, `ResolveCombinerOperand`; шейдер `L2Ue2Chain` | `FadeColor` в `Material2` combiner — **explicit throw** (807-808 chain); 16 missing props в корпусе (`material-ops-gap.md`) |
| **`FinalBlend.*`** (`FinalBlend.uc:7-26`) | `ReadFinalBlendFlags` (1054+), приоритет над `OutputBlending` в `ApplyBlend` (1127+) | `ZTest` кроме bool не исполняется (1081-1082); `FB_Add` в enum есть, в switch chain **нет** (1130-1140) |
| **`TexPanner` / `TexOscillator`** (`TexPanner.uc:14-15`; `TexOscillator` аналогично) | `ReadPanner` / `ReadOscillator`; runtime `L2Ue2MaterialRuntime.Update` → `ApplyUv` | Triggered-варианты в `KnownOps` (142), но без отдельной семантики триггера; missing props → log |
| **`TexScaler`** (`TexScaler.uc:14-17`) | UV в `UvMod` (scale/offset) | OK если props есть |
| **`TexRotator`** (`Engine.u`, поля rotation) | Частично: constant `RotTurns`; `TexRotationType` ≠ исполняемый → throw (959) | Анимированный rotator неполный |
| **`TexEnvMap.EnvMapType`** (`TexEnvMap.uc:14-22`) | `_EnvMapType` + sample в `L2Ue2Chain.shader` | Mesh/effect resolver **не** разворачивает `Specular=TexEnvMap'…'` в текстуру (`material-ops-gap.md` 98) |
| **`FadeColor` / `ColorModifier`** (`FadeColor.uc`; `ColorModifier.uc`) | `ResolveFadeColor`, `ReadColorModifier`; combiner operand | `HasColorModifier` блокирует перезапись blend из nested `OB_Normal` (1121-1124) |
| **`ConstantColor`** (`ConstantColor.uc`) | **Нет** в `KnownOps` (140-144) | Ссылка из chain → unknown op / ошибка |
| **`OpacityModifier`** (`OpacityModifier.uc`) | **Нет** в `KnownOps` | Цепочки с modifier не поддержаны |
| **`BumpShader` / `VertexColor` / `TerrainMaterial`** | **Нет** | World bake падает на props или упрощает до diffuse |
| **`Texture.ETextureFormat` / `CompFormat`** (`BitmapMaterial.uc:8-22`; `Texture.uc:58`) | umodel → PNG/TGA; Unity `FineageAssetImportRules` (562-577) | Потеря формата на экспорте: см. §2 |
| **`Texture.bMasked` / `bAlphaTexture` / `bTwoSided`** (`Texture.uc:36-38`) | Косвенно через Shader на brush face, не через поля Texture | Поля bitmap **не** читаются из props Texture exports |
| **Actor `DrawStyle` (particles)** (`Actor.uc` STY_*) | `L2EffectGeneratorMaterialConfigurator` | Отдельно от world `L2Ue2MaterialChain` |

### 1.3 OutputBlending ↔ Unity blend (механизм)

Оригинал: `Shader.EOutputBlending` (`Shader.uc:7-16`). Fineage: `ApplyBlend` (`L2Ue2MaterialChain.cs` 1119+) + правило UDN для **Opacity-слота** при `OB_Normal` (см. `duplicate-paths.md` §2 «Blend rule (login fern)»). Расхождение: `L2InterludeMaterialBinder` / `L2StaticMeshModulate2X` всё ещё выбирают opaque/modulate **без** полного chain на части bake-путей.

---

## 2. Форматы текстур и экспорт (`.utx` → ассеты)

### 2.1 Форматы в оригинале

`BitmapMaterial.ETextureFormat` (`Fineage-ref-extracted/scripts/Engine.u/BitmapMaterial.uc:8-22`):

| Значение | Имя | Альфа / примечание |
|----------|-----|-------------------|
| 0 | TEXF_P8 | Палитра; альфа из палитры / masked |
| 9 | TEXF_L8 | Одноканальный (density, masks) |
| 5 | TEXF_RGBA8 | Полный RGBA |
| 3/7/8 | TEXF_DXT1/3/5 | BC в GPU; DXT1 без альфы, DXT5 с альфой |
| 6 | TEXF_NODATA | Placeholder |

### 2.2 Пайплайн Fineage

| Шаг | Код | Поведение |
|-----|-----|-----------|
| Экспорт | `tools/interlude-extract/umodel_invoke.py` (`-export`, `package_argv` / `material_argvs`) | umodel раскодирует mips в PNG (и props) |
| Импорт props | `tools/interlude-extract/import_ue2_props.py` 1-30 | Байт-в-байт props; **не** перекодирует пиксели |
| Индекс | `build_ue2_material_gap.py` 84-97 | `ue2-texture-index.tsv` по файлам в `Data/Textures` |
| Unity import | `l2-unity/Assets/Editor/ImportPolicy/FineageAssetImportRules.cs` 562-577 | Политика BC7/DXT5/RGBA32 по YAML (`scripts/lib/asset_import_policy.py`) |

### 2.3 Потери и артефакты

| Сценарий | Где проявляется | Класс бага |
|----------|-----------------|------------|
| **P8/L8 → PNG** | umodel | Палитра/одноканальный → RGB(A); для **density** DecoLayer важна монотонность альфы |
| **DXT → PNG → BC7/DXT5 в Unity** | Import policy + повторное сжатие | **Дрейф альфы** на пороговых масках (grass density `L2DecoGenerator.CountForDensity` 45-49 зависит от `alpha/255`); EditMode тесты фиксируют рассинхрон DXT5 vs BC7 (`WorldAlphaCutoutImportEditModeTests.cs` 11) |
| **DXT1 diffuse** | Мир, UI без альфы | Ок при RGB; cutout должен идти через opacity slot / AlphaTest, не через формат |
| **Нет lossless mips в репо** | `agent2-mips/TextureExportRawDump.java` (вне main pipeline) | Нельзя верифицировать байты retail vs export без отдельного дампа |
| **Крупные текстуры** | Boss/world `.utx` (Valakas и т.д.) | Полный umodel export в `package_argv` → **раздувание** `Resources/`; downscale для export — roadmap (#2211 упоминает лимиты 4096 в policy) |

---

## 3. Здания: StaticMesh (`.usx`) и BSP (`.unr` / `.t3d`)

### 3.1 PolyFlags поверхности

Декод: полный набор в `L2MetaDataUtils.ParsePolyFlags` (`l2-unity/Assets/Scripts/Tools/Terrain/Utils/L2MetaDataUtils.Helpers.cs` 60-99). Узкий runtime-набор: `L2BspPolyFlags` (`L2BspPolyFlags.cs` 19-30).

| Флаг (оригинал, bit) | Парсится в t3d | Используется в рендер/collision Fineage | Разрыв |
|----------------------|----------------|----------------------------------------|--------|
| `PF_Invisible` (1) | Да | `ShouldRenderPolygon` false (57-60) | OK |
| `PF_NotSolid` (8) | Да | Не рендер; `ShouldCollide` false (94-97) | OK |
| `PF_Portal` (67108864) | Да | Не рендер (63-64) | OK |
| `PF_FakeBackdrop` (128) | Да | Исключён из world mesh (67-68); sky отдельно (74-82) | OK |
| `PF_Masked` (2) | Да | **Не** влияет на cull/blend — только material chain | В UE2 влияет на проход; у нас только Shader/AlphaTest |
| `PF_Translucent` (4) | Да | **Не** читается в `L2BspPolyFlags` методах | Прозрачность только из материала |
| `PF_Modulated` (64) | Да | **Не** используется в рендере BSP | Modulate2X на материале / отдельные шейдеры деревьев/воды |
| `PF_TwoSided` (256) | Да | Декодируется, **не** применяется к mesh BSP | Должно дублировать/усиливать `Shader.TwoSided` |
| `PF_Unlit` (4194304) | Да | Декодируется, **не** отключает lighting на полигоне | Свет через Unity scene, не UE2 lightmap |
| `PF_Semisolid` (32) | Да | `ShouldCollide` false (98-99) | OK |
| `PF_Mirrored` (134217728) | Parse only | Нет отдельной обработки winding | Зависит от CSG/вершин |

Доп. эвристики текстур: `IsBrushTextureRenderable` (`L2BspPolyFlags.cs` 124-147) — отсекает `L2_Skies`, `Engine.*`, `L2_ETC_Textures`, воду по substring; это **не** PolyFlags retail.

### 3.2 Lightmaps / vertex lighting

Оригинал: BSP + `PF_Unlit`, lightmaps (`Texture.LODSet` lightmap 7 в `Texture.uc:22-23`). Fineage: статический свет сцены; `L2StaticMeshVertexLight` — приближение для mesh. **Нет** импорта UE2 lightmap texels на brush.

### 3.3 StaticMesh: placement, scale, материалы

| Аспект | Оригинал | Fineage | Разрыв |
|--------|----------|---------|--------|
| Placement | `Actor.Location/Rotation/DrawScale/DrawScale3D/PrePivot` | `L2Ue2ActorXform.Evaluate` (`L2Ue2ActorXform.cs` 24-48) | Отриц. `DrawScale3D` → отриц. localScale; non-permutation basis → **error, ось не масштабируется** (85-90) |
| Mesh yaw | — | `L2MapStaticMeshBuilder.MeshLocalYawFix` (10-15) | +90° для Interlude FBX; Shnok = 0 |
| Материалы слотов | `.usx` + import table | `L2StaticMeshActorMaterialSlots`, `qualify_staticmesh_props_materials.py` | Material= пути переписываются из dump `.usx` |
| Collision | `bBlockActors` / foliage traces | `L2StaticMeshColliderBake` (8-56) | Листья по shader role / AlphaTest, не по `PF_*` |
| Дубликаты shader path | — | World: chain; bake: `L2Ue2ShaderProps` + binder | См. §4 |

### 3.4 `.unr` / merge BSP

`tools/interlude/merge_level_bsp.py` 50-95 — те же PF-биты для compiled BSP. Python тесты: `test_merge_level_bsp.py`. Fineage tile bake: `L2BrushBuilder.*` фильтрует через `L2BspPolyFlags`.

---

## 4. Параллельные и дублирующие пути

Сводка с `Docs/architecture/duplicate-paths.md` + специфика материалов/геометрии:

| # | Что дублируется | Путь A | Путь B (+) | Статус |
|---|-----------------|--------|------------|--------|
| 1 | Запись render state | `L2Ue2MaterialApply` | `L2MaterialBuilder.Save.*`, `L2InterludeMaterialBinder`, actor setup | Guard `check-render-state-writers.py`; routing open |
| 2 | Классификация материала | `L2Ue2MaterialChain.Eval` | `L2Ue2ShaderProps.Analyze` | Editor/bake vs runtime |
| 3 | Выбор шейдера мира | `L2/World/Ue2Chain` | `L2/World/TreeLeafModulate2X`, `L2StaticMeshModulate2X`, `L2Water*`, URP Lit | `ApplyWorldShaderForRole` (Apply 329+) |
| 4 | Props на диске | `Data/Textures/<Class>/…` | `SysTextures/.../Materials`, `StaticMeshes/.../StaticMesh` | **Разные roots по типу ассета** (resolved §1 duplicate-paths) |
| 5 | Экспорт UE пакетов | `umodel_invoke.material_argvs` (per-object) | `package_argv` (whole `.utx`) | Второй — риск огромных текстур |
| 6 | PolyFlags decode | `L2MetaDataUtils.ParsePolyFlags` | `L2BspPolyFlags.Decode` (subset) | Два источника truth для имён флагов |
| 7 | Отчёт gap | `build_ue2_material_gap.py` | `l2-unity/docs/interlude-ref/world/material-ops-gap.md` | Генерируемый; устаревшие строки в `build_render_parity.py` 570 про «TexPanner не исполняется» — **ложь** относительно текущего chain |
| 8 | Water | `L2WaterMaterial` + `L2WaterModulate2X.shader` | `L2Ue2MaterialChain` для water shaders | См. `Docs/architecture/water.md` |

**Хаки / исключения**

- `L2VillageStatuePanner` заменён на `L2Ue2MaterialRuntime` (комментарий Runtime 7-10).
- Texture heuristics на BSP: вода/sky/engine без PolyFlags.
- `build_render_parity.py` — устаревшая матрица «diffuse only» для части строк.

---

## 5. План унификации (P0–P2) и автоматические стражи

### P0 — корректность видимого мира

| Задача | Механизм | Страж |
|--------|----------|-------|
| Один eval для bake и runtime | Все bake menu (`L2InterludeMaterialBinder`, `L2MaterialBuilder`) вызывают `L2Ue2MaterialChain.Evaluate` + `Apply` | Расширить `check-render-state-writers.py`: 0 `TO_ROUTE` для `_Cull/_SrcBlend` вне Apply |
| Закрыть 16 missing modifier props | Lossless dump `.utx` → `import_ue2_props.py` | CI: `build_ue2_material_gap.py` → 0 missing; fail если `material-ops-gap.md` растёт |
| Ambiguous short shader names | Ключ `(package, materialName)` в индексе props | EditMode: `L2Ue2MaterialChainEditModeTests` + новый тест на коллизии из gap-дока |
| BSP `PF_Translucent` / `PF_Modulated` | Либо map в blend на bake, либо assert «material chain covers» | EditMode на fixture polygons с флагами + эталонный blend |

### P1 — текстуры и деко

| Задача | Механизм | Страж |
|--------|----------|-------|
| Стабильные density masks | Экспорт L8/alpha без double BC (`asset_import_policy` правило для `**/Deco/**` / terrain alpha) | `L2DecoArchiveDensityMaskEditModeTests` + hash fixture |
| Крупные `.utx` | `package_argv` запрет для текстур >N px без whitelist; optional downscale в export | `scripts/check-texture-dimensions.py` на `Resources/Data/Textures` |
| DXT parity | Опциональный raw mip dump (`TextureExportRawDump`) в CI sample | Сравнение mean alpha на 3 эталонных масках |

### P2 — полнота UE2 material ops

| Задача | Механизм | Страж |
|--------|----------|-------|
| `TexEnvMap` на specular slot (mesh FX) | Развернуть в `L2EffectMeshMaterialResolver` или secondary pass | PlayMode/EditMode quest arrow / gold cube |
| `ConstantColor`, `OpacityModifier` | Добавить в `KnownOps` + eval | Unit на synthetic props |
| `FinalBlend.FB_Add` | Ветка в `ApplyBlend` | Shader test vector |
| `NormalMap` / `BumpShader` | Отдельный шейдер или отказ с loud error на bake | Scanner committed props с `NormalMap=` |
| PolyFlags ⊇ runtime | Сгенерировать `L2BspPolyFlags.Table` из одного TSV с `ParsePolyFlags` | Python self-check в `ci-client-guards.sh` |
| Удалить `L2Ue2ShaderProps` | Миграция call sites на `Eval` | Grep guard: новые ссылки на `L2Ue2ShaderProps` запрещены |

---

## 6. Быстрые ссылки на тесты (уже в репо)

| Область | Тест |
|---------|------|
| Material chain | `L2Ue2MaterialChainEditModeTests`, `BspShaderTextureChainEditModeTests` |
| BSP | `DarkElfVillageBspCsgEditModeTests`, `ElvenVillageBspCsgEditModeTests`, `OrcStartingTemple18_14BspEditModeTests` |
| Sky / brush textures | `L2SkyZoneMaterialEditModeTests` |
| Deco density | `L2DecoArchiveDensityMaskEditModeTests` |
| Domain props reader | `tools/client-domain.Tests/L2DecoMapReaderTests` |

---

## 7. Резюме для трекера

1. **Единый механизм материалов** уже есть (`L2Ue2MaterialChain` + `L2Ue2Chain.shader`), но **editor/bake и классификатор `L2Ue2ShaderProps`** остаются вторым путём.
2. **16** missing modifier props и **ambiguous** short names — данные, не рендер-код.
3. **BSP PolyFlags** в Fineage управляют видимостью/collision **уже**, но `Masked/Translucent/Modulated/Unlit/TwoSided` на полигоне почти не связаны с шейдером.
4. **Текстуры**: umodel PNG + Unity recompress — главный источник **альфа-дрейфа** для deco/terrain masks; огромные пакеты бьют по размеру репо.
5. **StaticMesh**: трансформы централизованы в `L2Ue2ActorXform`; материалы — через props + slots; collision отделяет foliage по shader/AlphaTest.