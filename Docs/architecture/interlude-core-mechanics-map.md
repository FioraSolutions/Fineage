# Interlude: базовые клиентские механики и взаимодействие с миром — карта исходников (#2428)

Исследование для [#2428](https://github.com/FioraSolutions/Fineage/issues/2428). Стиль и формат согласованы с [#2426](Docs/architecture/interlude-npc-animation-map.md) и [#2424](Docs/architecture/interlude-character-paperdoll-map.md).

**Цель:** сопоставить стейт-машину и сетевые границы оригинального Interlude-клиента (UE2 + `NWindow`/`Interface` + нативные пакеты) с текущим пайплайном Fineage (`l2-unity/`, `tools/`) — от логина до HUD, движения, таргета и боя.

---

## Источники (цитируемые)

| Слой | Путь на Mac / в репозитории |
|------|-----------------------------|
| Декомпил `NWindow.u` | `~/Projects/Fineage-ref-extracted/scripts/nwindow.u/` (`UIScript.uc`, `UIEventManager.uc`, `Interactions.uc`) |
| Декомпил `Interface.u` | `~/Projects/Fineage-ref-extracted/scripts/Interface.u/` (окна HUD; **лobby-окна в `.uc` не извлечены** — логика в `nwindow.dll` / бинарном UI) |
| Декомпил `Engine.u` | `~/Projects/Fineage-ref-extracted/scripts/Engine.u/` (`Pawn.uc`, `LineagePlayerController.uc`, `SceneManager.uc`) |
| Каталог UI (layout) | `l2-unity/docs/ui-original/`, `l2-unity/Docs/interlude-ref/` |
| Fineage: сессия / зона | `l2-unity/Assets/Scripts/Networking/Net/` (`NetSession`, `NetLobbyFlow`, `NetOpcode`) |
| Fineage: мир / apply | `l2-unity/Assets/Scripts/Game/WorldApply/` (`WorldPacketApply`) |
| Fineage: контроллер | `l2-unity/Assets/Scripts/Controller/`, `.../StateMachine/` |
| Fineage: геодата | `l2-unity/Assets/Scripts/Terrain/Geodata/` |
| Аудит дублей | `Docs/architecture/duplicate-paths.md` |
| Архитектура Net | `l2-unity/docs/CLIENT_ARCHITECTURE_REVIEW.md`, `Docs/ARCHITECTURE_NET.md` (если есть) |

**Ограничение:** handshake логина/выбора персонажа в retail живёт в нативе (`nwindow.dll` → `execRequest*` в `UIScript.uc`). UnrealScript-окна лобби в `Interface.u` в локальном дампе **не найдены**; ниже цитируются события (`EV_LoginOK`, `EV_GamingStateEnter`) и natives как контракт UI↔движок.

---

## 0. Конвейер высокого уровня

```mermaid
flowchart TB
  subgraph interlude [Interlude client]
    NW[nwindow.dll natives UIScript.uc]
    IF[Interface.u windows]
    EV[UIEventManager events]
    LPC[LineagePlayerController + Pawn]
    NW --> EV
    EV --> IF
    NW --> LPC
    LPC --> Pawn[Pawn movement / ClientSetLocation]
  end
  subgraph fineage [Fineage Unity]
    NL[NetLobbyFlow + CharSelectWindow]
    NS[NetSession NetZoneDispatch]
    WPA[WorldPacketApply + EntityActionMachine]
    PC[PlayerController + PlayerStateMachine]
    SL[SceneLoader tile streaming]
    UI[L2GameUI HUD windows]
    NL --> NS
    NS --> WPA
    WPA --> PC
    NS --> SL
    NS --> UI
  end
```

| Этап | Оригинал (контракт) | Fineage (реализация) |
|------|---------------------|----------------------|
| UI state | `RegisterState` / `SetUIState` / `GetUIState` (`UIEventManager.uc:1125-1138`) | `GameState` enum (`GameState.cs:1-12`) + `LobbyFlowController` |
| Вход в мир | `EV_GamingStateEnter = 150` (`UIEventManager.uc:20`) | `NetSession.ApplyEntitySpawn` → `OnCharacterSelect` (`NetSession.ZoneApply.Core.cs:97-102`) |
| Команды в мир | `RequestAttack`, `RequestAction`, `UseSkill` (`UIScript.uc:67-74`, `499-500`) | `ZoneCommands.Send(*Command)` → `FineageZoneTransport` / `NetSession` |
| Применение пакетов | нативный game loop (нет `.uc`) | `NetZoneDispatch` → `WorldPacketApply` / `EntityActionMachine` |

---

## 1. Жизненный цикл сессии

### 1.1. Оригинал: UI-события и стейты

| Механизм | file:line | Смысл |
|----------|-----------|--------|
| `EV_LoginOK` / `EV_LoginFail` | `UIEventManager.uc:7-8` | Успех / провал логина → окна лобби |
| `EV_Restart` | `UIEventManager.uc:9` | Меню рестарта после смерти |
| `EV_GamingStateEnter` / `Exit` | `UIEventManager.uc:20-21` | Переход в игровой HUD / выход |
| `RegisterState(Window, "GamingState")` | `OptionWnd.uc:51`, `HelpHtmlWnd.uc:7` | Окно живёт только в игре |
| `RegisterState(Window, "LoginState")` | `OptionWnd.uc:52`, `HelpHtmlWnd.uc:8` | Окно доступно на логине |
| `SetUIState("LoginState")` | `ReplayListWnd.uc:101` | Принудительный возврат к логину |
| `RegisterState` / `SetUIState` natives | `UIEventManager.uc:1125-1129` | Движок переключает стейт-машину окон |

Вход в **GamingState** дергает HUD, напр. `SystemMsgWnd` слушает `150` (`SystemMsgWnd.uc:5-23`), `Shortcut` сбрасывает чат-флаги при уходе из GamingState (`Shortcut.uc:35-46`).

**Сцены / кат-сцены:** `SceneManager` отцепляет pawn от `LineagePlayerController` и запускает интерполяцию камеры (`SceneManager.uc:93-140`) — используется для роликов и лобби-камер, не для seamless world.

### 1.2. Fineage: `GameState` и лобби

| Состояние | file:line |
|-----------|-----------|
| Полный enum | `GameState.cs:1-12` (`LOGIN_SCREEN` … `IN_GAME`) |
| Список серверов | `LobbyFlowController.Zone.Core.cs:7-14` → `SERVER_LIST` |
| Char select | `LobbyFlowController.Zone.Core.cs:16-22` → `CHAR_SELECT`, камера `CharSelect` |
| Создание персонажа | `LobbyFlowController.Zone.Core.cs:34-41` → `CHAR_CREATION` |
| Enter world (UI) | `LobbyFlowController.Zone.Core.cs:24-31` → `IN_GAME`, `LoadSWMap()` |
| Старт с кнопки | `CharSelectWindow.Actions.Core.cs:16-31` → `NetSession.SelectCharacter` |
| Guard enter-world | `CharSelectEnterWorld.cs:6-18` → UI success/fail |
| Подключение login | `NetLobbyFlow.Roster.Core.cs:18-19` → `ConnectAsync` login host |
| Handoff в зону | `NetLobbyFlow.Enter.cs:8-17` → `EnterZoneWithHandoff` |
| Выбор персонажа (wire) | `NetLobbyFlow.Roster.Core.cs:60-77`, opcode `NetOpcode.SelectCharacter = 0x0207` (`NetOpcode.cs:18`) |

**Спавн локального игрока (единая точка после handoff):** `NetSession.ZoneApply.Core.cs:9-106` — `EntitySpawn` self: stash `PlayerInfoInterlude`, `CharSelectEnterWorld.Succeeded()`, `DisposeLobby()`, `OnCharacterSelect()`.

### 1.3. Релогин, смена персонажа, рестарт

| Сценарий | Оригинал | Fineage |
|----------|----------|---------|
| Restart to char | `EV_Restart` + natives `RequestRestartPoint` (`UIScript.uc:103-104`) | `ExitWindow.Helpers.cs:80-85` → `RestartToCharacterSelect`; `DeadWindow.cs:73` → `RequestRestartPointCommand` |
| Ответ сервера на restart | (пакет в game loop) | `NetZoneDispatch.Handlers.cs:424-446` → `RestartResponse` → `RestartToCharacterSelect` |
| Фактический UX рестарта | Возврат к char select | `GameManager.Flow.Helpers.cs:9-32` → **login screen**, не char select (осознанное расхождение, комментарий `23-24`) |
| Обрыв login при enter | — | `NetLobbyFlow.Lifecycle.cs:51-53`, `NetSession.ZoneConnect.cs:65-66` → `CharSelectEnterWorld.Failed` |

### 1.4. Телепорт

| Слой | Оригинал | Fineage |
|------|----------|---------|
| Gameplay teleporter | `GamePlay.u/Teleporter.uc`, `ACTION_TeleportToPoint.uc:32` (`PlayTeleportEffect`) | `NetOpcode.TeleportToLocation = 0x0320` (`NetOpcode.cs:61`) |
| Применение | натив `ClientSetLocation` на pawn (`Pawn.uc:1909-1916`) | `NetSession.ZoneApply.Combat.Helpers.cs:74-79` → `TeleportToLocationApply` / `PresenceApply` |
| После TP локальный игрок | ValidatePosition + appearing (Mobius) | `World.Query.cs:87-115` — `ValidatePositionCommand` + `AppearingCommand` |
| Компонент позы | — | `PlayerTeleport.cs` (snap + grounded) |

### 1.5. Стриминг тайлов (seamless world)

| Слой | Оригинал | Fineage |
|------|----------|---------|
| Переход между картами | Загрузка `.unr` / смена level (Engine) | `SceneLoader.StreamingLoad.Core.cs:10-61` — кольцо `wanted` тайлов по позиции игрока |
| Каталог допустимых тайлов | — | `TileStreamingManifest.cs:4-50`, `MapTileLoadPolicy.cs:9` |
| Ошибка отсутствующего тайла | — | `SceneLoader.StreamingLoad.Core.cs:36-44` — throw `MapTileLoadPolicy.Missing` (без silent fallback) |
| Радар / активная карта | `EV_SetRadarZoneCode` (`UIEventManager.uc:16`) | `L2ZoneRender.SetActiveMap(standing)` (`SceneLoader.StreamingLoad.Core.cs:23`) |

**Разрыв P1:** оригинал меняет level целиком; Fineage — additive scenes + manifest. Нужны guards на «игрок стоит на тайле вне manifest» и на согласованность геодаты при unload соседа.

---

## 2. Движение, камера и таргет

### 2.1. Оригинал: pawn и контроллер

| Поле / API | file:line | Роль |
|------------|-----------|------|
| `GroundSpeed`, `MoveToPawnAdjust` | `Pawn.uc:218`, `466` | Скорость по земле, дистанция остановки у цели-pawn |
| `ClientSetLocation` | `Pawn.uc:1909-1916` | Серверный snap позы на клиенте |
| `bKeyboardMoving`, joypad | `LineagePlayerController.uc:75-86` | WASD / геймпад |
| Zoom / dist | `LineagePlayerController.uc:45-46`, `88-89`, `403-407` | `CurZoomingDist`, `Min/MaxZoomingDist` |
| `ValidateLocationTime` | `LineagePlayerController.uc:73` | Таймер validate position |

**UI → сервер (клик, таргет, атака):**

| Native | file:line |
|--------|-----------|
| `RequestAttack(ServerID, Loc)` | `UIScript.uc:67-68` |
| `RequestAction(ServerID, Loc)` | `UIScript.uc:70-71` |
| `RequestAssist(ServerID, Loc)` | `UIScript.uc:73-74` |
| `RequestTargetUser(ServerID)` | `UIScript.uc:76-77` |
| `RequestTargetCancel()` | `UIScript.uc:28-29` |

Клиентская геодата в `.uc` **не экспонируется**; pathing — натив + серверные `MoveToLocation` / `CharMoveToLocation`.

### 2.2. Fineage: click-to-move, WASD, намерения

| Путь | file:line | Примечание |
|------|-----------|------------|
| Клик / курсор / дроп | `ClickManager.Click.Helpers.cs`, `WorldPointerPick.cs` | drop → entity → move; `WorldPointerBlockerMask` vs `EntityClick`/`DropItem` (ε≈0.3 m) |
| Клик по земле (move) | `WorldPointerPick.Resolve` → `OnClickToMove` | ближайший solid blocker или `EntityPick.TryPickMove` |
| Локальная предикция | `ClickManager.Move.Core.cs:74-86` | `PredictLocalMoveTo` → `PlayerStateMachine.ChangeIntention(MOVE_TO)` |
| Отправка на зону | `ClickManager.Move.Core.cs:59-68` | `MoveToCommand` через `ZoneCommands` |
| Блок при касте / swing | `ClickManager.Move.Core.cs:10-13`, `17-24` | Parity с Mobius defer move |
| WASD | `KeyboardMoveController.Helpers.cs:6-63` | Шаг `_stepMeters`, интервал send; **без** client pathfind |
| Движение pawn | `PlayerController.Move.Core.cs:7-75` | walk→run gait `L2PlayerMoveGait` |
| Move-to-pawn | `NewMoveToPawnIntention.Core.cs:28-38` | Дистанция из пакета ≈ `MoveToPawnAdjust` |
| Init от пакета | `PlayerController.Move.Helpers.cs:43-70` | `MoveToPawnDto` |
| Стейт-машина | `PlayerStateMachine.cs:6-29` | `Intention` + `CreateIntentionPlayer.cs:16` |

**Геодата / pathfind:**

| Компонент | file:line | Статус |
|-----------|-----------|--------|
| `PathFinder` A* + smooth | `PathFinder.Search.Helpers.cs:8-38` | Есть |
| `PathFinderController` | `PathFinderController.cs:133-146` | **Путь отключён** (закомментирован factory) |
| Фактический click-move | `ClickManager.Move.Core.cs:74-86` | Прямая линия + серверная коррекция |

**Разрыв P0:** retail клиент строит маршрут по геодате для длинных кликов; Fineage шлёт целевую точку без активного client pathing → визуальные «скольжения» и расхождение до server path.

### 2.3. Камера

| | Оригинал | Fineage |
|---|----------|---------|
| Класс | `LineagePlayerController` zoom/dist (`LineagePlayerController.uc:403-407`, `474+`) | `CameraController` (`CameraController.Control.cs:7-48`) |
| Follow / collision | Volume / hit-check flags (`LineagePlayerController.uc:18-22`) | `CameraCollisionDetection` в `SetTarget` (`CameraController.Control.cs:46-47`) |
| Lobby cameras | `SceneManager` + pawn unpossess | `LoginLobbyPresentation.cs`, `LobbyFlowController` `SwitchCamera` |

**Разрыв P2:** таблицы `FixedDefaultCamera*` (`LineagePlayerController.uc:24-29`) не сведены с Fineage preset-ами; free-fly debug (`FreeFlyCamera`) не в retail.

### 2.4. Таргет, ассист, радиус интеракции

| | Оригинал | Fineage |
|---|----------|---------|
| UI target window | `TargetStatusWnd.uc:8-20` — events `980`/`990`/HP (`UIEventManager.uc:104-105`) | UI `HudCorePacketServices.Target` (`L2GameUI.Load.Core.cs:62-64`) |
| `EV_TargetUpdate` | `UIEventManager.uc:104` | Пакетный apply → `TargetManager` |
| Выбор | `RequestTargetUser` | `ClickManager.Click.Helpers.cs:48-57`, `TargetManager.Selection.Core.cs:7-37` |
| Cancel / Escape | `RequestTargetCancel` | `L2GameUI.Input.Core.cs:130-139` |
| Attack target vs select | natives `RequestAttack` vs target | `SetAttackTarget` (`TargetManager.Selection.Core.cs:40-43`); `AutoAttackStart` on wire |
| NPC talk range | (server `INTERACTION_DISTANCE`) | `NetNpcSession.InteractionDistance = 250` (`NetNpcSession.cs:10-11`) — Mobius parity |
| Pick drops | — | `ClickManager.Click.Helpers.cs:24-36` — отдельный `DropPicker` |

**Дубли P1:** цвет таргета и attack-target ведутся в `TargetManager` + поля на `DomainPacketServices.LocalPlayer` (`Selection.Core.cs:36-37`) — два источника truth для UI.

---

## 3. Бой, скиллы, хотбар и системные окна

### 3.1. Оригинал: события HUD и команды

| Событие | file:line | Окно-потребитель |
|---------|-----------|------------------|
| `EV_UpdateHP` … `EV_UpdateMaxCP` | `UIEventManager.uc:24-29` | `DetailStatusWnd.uc:14-21`, `TargetStatusWnd.uc:12-16` |
| `EV_ReceiveAttack` | `UIEventManager.uc:32` | Combat feedback |
| `EV_ReceiveMagicSkillUse` | `UIEventManager.uc:33` | Cast / FX |
| `EV_ShortcutUpdate` / `PageUpdate` | `UIEventManager.uc:69-70` | Skillbar / shortcuts |
| `EV_ChatMessage` / `EV_SystemMessage` | `UIEventManager.uc:58`, `64` | `ChatWnd.uc:44` (и фильтры damage) |
| `EV_AbnormalStatus*` | `UIEventManager.uc:101-103` | Buff tray |
| `UseSkill(SkillID)` | `UIScript.uc:499-500` | Hotbar → native cast pipeline |
| `DoAction(ActionID)` | `UIScript.uc:496-497` | Emote / sit / social |

`DetailStatusWnd` на `OnEnterState` сбрасывает user info (`DetailStatusWnd.uc:26-30`) — типичный паттерн «при входе в GamingState перерисовать HUD».

### 3.2. Fineage: очередь действий и бой

| Подсистема | file:line | Роль |
|------------|-----------|------|
| `EntityActionMachine` | `EntityActionMachine.Combat.Core.cs:8-70` | Die / cancel attack / stance |
| `WorldPacketApply.Combat.*` | `WorldPacketApply.Combat.Core.cs` | Attack, `AutoAttackStart/Stop`, skill packets |
| Wire opcodes | `NetOpcode.cs:111-114` | `AutoAttackStart = 0x0353`, `Stop = 0x0354` |
| Apply stance | `NetSession.ZoneApply.Combat.Core.cs:92-101` | Queue → `WorldPacketApply` |
| Локальный swing lock | `ClickManager.Move.Core.cs:20-24` | Defer move while swinging |

**Auto-attack:** сервер шлёт stance; клиент поднимает оружие через apply (комментарии Mobius в `NetSession.ZoneApply.Combat.cs`).

### 3.3. Кастбар, кулдауны, скиллбар

| | Оригинал (концепт) | Fineage |
|---|-------------------|---------|
| Cast gauge | SetupGauge / skill time (Creature.java в комментариях) | `CastBarOverlay.cs:5-36` — clock only |
| Отрисовка gauge | (на pawn / UI) | `NameplateCastBarDrawer` + `CastBarOverlay.Remaining01` |
| Skill reuse UI | Shortcut window masks | `SkillbarWindow.Shortcuts.Helpers.cs:78-84`, `CooldownAnimationService.Core.cs:7` |
| Reuse с wire | — | `NetSession.ZoneApply.Gear.Helpers.cs:39-41`, `PlayerWorldApply.Helpers.cs:20-27` |
| Дубль cooldown path | — | Skillbar **и** SkillListWindow каждый со своим `CooldownAnimationService` |

**Magic pipeline:** `MagicSkillPresentation`, `SkillCastSound`, `EntityActionSkill` (см. `WorldPacketApply.Combat.Helpers.cs:113-118`) — **единый** путь для remote cast; локальный каст блокирует move (`KeyboardMoveController.Helpers.cs:12-13`).

### 3.4. Системный чат / damage feed / базовый HUD

| Окно retail | Interface.u | Fineage |
|-------------|-------------|---------|
| Chat + tabs | `ChatWnd.uc:1-57` | `ChatWindow` + `L2GameUI` |
| System messages | `SystemMsgWnd.uc:3-23` | System tab / filters (см. ui-original) |
| Status HP/MP/CP | `DetailStatusWnd.uc:12-24` | Status windows under `UI/Game/` |
| Shortcuts | `ShortcutWnd` / `Shortcut.uc` | `SkillbarWindow` |
| Abnormal buffs | `AbnormalStatusWnd` | `BufferPanel.Core.cs:37` (stash до EnterWorld) |

**EnterWorld stash:** несколько окон принимают пакеты до построения UI (`SkillbarWindow.Layout.Core.cs:37`, `InventoryWindow.Tabs.Core.cs:48`, `BufferPanel.Core.cs:37`) — осознанный буфер, не дубль протокола.

---

## 4. Сравнение с Fineage: единый пайплайн vs дубли

### 4.1. Уже на общем пайплайне (целевой SoT)

| Concern | Единая точка | file:line |
|---------|--------------|-----------|
| Zone I/O | `NetSession` read loop → `NetZoneDispatch` | `NetZonePacketDecoder.cs`, `NetZoneDispatch.Handlers.cs` |
| Apply в мир | `WorldPacketApply` (+ `UserWorldApply`, `EntityWorldApply`) | `WorldPacketApply.Apply.cs` |
| Исходящие команды | `ZoneCommands.Send(INetworkCommand)` | `FineageZoneTransport.Commands.World.cs` |
| Move outbound | `MoveToCommand` / `ValidatePositionCommand` | `ClickManager.Move.Core.cs:68`, `World.Query.cs:105-107` |
| Lobby enter | `NetLobbyFlow` + `CharSelectEnterWorld` | см. §1 |
| Entity pick | `WorldPointerPick` + `EntityPick` (#930, #3054) | `NpcCursorManager` shares `Resolve`; raw `EntityPick.TryPick` for tests |

См. также `CLIENT_ARCHITECTURE_REVIEW.md:237-258` — сходимость через `IWorldDomainSink` / `IZoneTransport` после #562–#568.

### 4.2. Оставшиеся дубли / расхождения

| # | Проблема | Доказательство | Приоритет |
|---|----------|----------------|-----------|
| D1 | **Restart UX:** retail → char select; Fineage → login screen | `GameManager.Flow.Helpers.cs:23-29` | P1 |
| D2 | **Client pathfind выключен** при наличии `PathFinder` | `PathFinderController.cs:133-146` vs `ClickManager` straight line | P0 |
| D3 | **Два cooldown service** на skillbar и skill list | `SkillbarWindow.Core.cs:15`, `SkillListWindow.List.cs:14` | P2 |
| D4 | **Target state** на entity + `TargetManager` | `TargetManager.Selection.Core.cs:36-37` | P1 |
| D5 | **Legacy `CharacterSelector`** (закомментированный Interlude send) | `CharacterSelector.Select.Helpers.cs:18` | P2 (мёртвый хвост) |
| D6 | **`PathFinderController.Instance`** — obsolete singleton pattern | `PathFinderController.cs:27-29` | P2 (#137 seam) |
| D7 | Material/render дубли (не core mechanics, но HUD блокеры) | `duplicate-paths.md` §2-3 | P2 |
| D8 | **Teleport → ValidatePosition** только в `World.Query` для player entity | локальный TP vs remote | P1 |

### 4.3. Протокол

| Тема | Статус |
|------|--------|
| Opcodes zone | Централизованы в `NetOpcode.cs`; тесты `tools/client-domain.Tests/NetWireContractTests.cs` |
| Login vs game | Отдельный `NetLobbyFlow` TCP; handoff → zone (`NetLobbyFlow.Enter.cs:8-17`) |
| Interlude `GameClient` path | Удалён / не primary; `FineageZoneTransport.BeginSession` (`FineageZoneTransport.Core.cs:7-18`) |

---

## 5. Приоритизированный backlog (карточки на реализацию)

### P0 — блокеры gameplay / UX

1. **Включить client geodata pathing для click-to-move** — wired `PathFinder` → `PredictLocalMoveTo` / визуальный path; сервер остаётся authority. Файлы: `PathFinderController`, `ClickManager.Move.Core.cs`.
2. **Согласовать move-to-pawn stop distance** с retail (`MoveToPawnAdjust` + collision) — регрессии у NPC/door; тест на `NewMoveToPawnIntention.Core.cs:28-38`.
3. **Единый EnterWorld HUD contract** — документировать порядок пакетов (`ShortCutInit`, `SkillList`, `AbnormalStatus`) и fail при пропуске без silent empty HUD.

### P1

4. **Restart → char select** (опция) vs login-only — флаг или parity с `EV_Restart` / retail menu.
5. **Target selection SoT** — один store (`TargetManager` или domain player), UI read-only.
6. **Tile streaming guards** — EditMode: позиция на границе тайла + manifest; unload не ломает геодату.
7. **Teleport local player** — всегда `ValidatePosition`+`Appearing` через один helper (не только `World.Query.cs:87-115`).

### P2

8. **Cooldown UI** — один `CooldownAnimationService` / bus для skillbar + skill learn.
9. **Удалить мёртвый `CharacterSelector` Interlude send** и CI guard на `SendRequestSelectCharacter`.
10. **Camera tables** — импорт `FixedDefaultCamera*` в data-driven preset.
11. **Свести `KeyboardMoveController` send rate** с retail keyboard pending (`LineagePlayerController.uc:81-82`).

---

## 6. Предлагаемые domain / EditMode guards

| Тест / guard | Тип | Что ловит |
|--------------|-----|-----------|
| `GameState_transitions_are_monotonic_in_lobby_flow` | EditMode | Недопустимые прыжки `GameState` без `LobbyFlowController` |
| `CharSelect_enter_world_sets_IsEntering_and_clears_on_success_fail` | EditMode | Зависший `_startButton` / timeout `CharSelectWindow.Enter.cs:40-47` |
| `Click_to_move_sends_MoveToCommand_with_L2_coords` | Domain (`tools/client-domain.Tests`) | Round-trip unity↔L2j в `MoveToCommand` |
| `ValidatePosition_after_local_teleport_always_sent` | EditMode scanner | Прямые teleport без `AppearingCommand` |
| `NetOpcode_handlers_have_WorldPacketApply_delegate` | Python CI (`check-net-zone-inbound-opcodes.py`) | Новый opcode без apply |
| `PathFinderController_is_wired_or_marked_explicitly_disabled` | EditMode | Регресс «pathfind включили наполовину» |
| `TargetManager_clear_sends_RequestTargetCanceld` | EditMode | Escape не шлёт cancel (`L2GameUI.Input.Core.cs:130`) |
| `AutoAttackStart_applies_only_via_WorldPacketApply` | Source scanner | Второй listener stance |
| `Skillbar_ShowCooldown_called_from_single_apply_path` | EditMode | Тройной вызов reuse UI |
| `TileStreamingManifest_covers_PlayerSpawn_tiles` | EditMode data | Spawn на тайле вне manifest |

---

## 7. Связанные документы и тикеты

- Дубли путей: `Docs/architecture/duplicate-paths.md` (движение/rotate/dialog — § late rows).
- NPC / анимации (соседний research): `interlude-npc-animation-map.md` (#2426).
- Paperdoll / sit: `interlude-character-paperdoll-map.md` (#2424).
- CI selection: `scripts/ci-unity-test-selection.py` — добавить fixture при появлении тестов выше.

---

## 8. Ограничения этого документа

- Lobby `.uc` не в локальном `Interface.u`; логин описан через `UIScript` natives и `UIEventManager` events.
- Бинарный game loop (парсинг конкретных opcodes Interlude CT0) не реверсился byte-by-byte; Fineage opcodes верифицированы через `NetOpcode` + Mobius references в комментариях.
- PlayMode скриншоты retail vs Fineage не приложены (research-only PR).

---

*Документ подготовлен в ветке `cursor/research-2428-core-mechanics-6102` ([agent 1], #2428).*