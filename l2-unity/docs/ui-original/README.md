# Original Interlude UI window layouts

These JSON files are the pixel-level layout of the retail Interlude UI, extracted so Unity work can follow the AGENTS.md rule: **original layout + original textures, pixel-perfect**. They are text only. Do not commit `Interface.xdat`, `Interface.u`, `nwindow.dll`, or `.utx` files.

## Source of truth

| Window | Retail source | Notes |
| --- | --- | --- |
| StatusWnd, TargetStatusWnd, ChatWnd, AbnormalStatusWnd, PetStatusWnd, SummonedStatusWnd, MinimapWnd, MinimapWnd_Expand, TownMapWnd, RadarContainerWnd (RadarMapWnd), RadarWnd | `system/interface.xdat` | Unencrypted Interlude xdat. Schema is acmi `xdat_editor_schema` **ct0** ([github.com/acmi/xdat_editor_schema](https://github.com/acmi/xdat_editor_schema)). |
| PrivateShopWnd (personal store sell/buy/package setup and browse) | `system/interface.xdat` | Same 256×401 `Store1_back` plate as ShopWnd; manage footer uses Stop / Message / Start at y=372 and `CheckBulk` at (11, 350). See `PrivateShopWnd.json`. |
| Character select lobby (NCLobbyWnd / Function / Start, Name/HP/MP/Exp card, Start/Create/Delete/Re-Login) | `system/nwindow.dll` | **Not in Interface.xdat.** Local rects from `OnCreate` / `OnPaint`. Screen anchors from the builder at `0x1017D410` (see `CharacterSelect.json`). |
| Login (`LoginLogoWnd`, `NCAuthWnd`, `NCLoginFunctionWnd`) | `system/nwindow.dll` | **Not in Interface.xdat.** Builder `0x1013D810`, auth `OnCreate` `0x1017F9A0`, menu `OnCreate` `0x1017DD60`. See `Login.json`. |
| Server select (`NCLoginServerWnd`, `NCServerSelectListCtrl`, `NCServerSelectWnd`) | `system/nwindow.dll` | **Not in Interface.xdat.** Builder `0x1013D810`; list columns Name/Traffic/Ping/Type from header chrome `0x101A7D80`; `serverselect_back` assigned there (`0x10292068`); skin `sek.cbui141` (retail `systextures/sek.utx`, Ver121 decrypt). See `ServerSelect.json`. |

There is no Interlude `CharacterSelectWnd` (or `LobbyWnd`) record in `interface.xdat`. The closest xdat texture reuse is `L2UI_CH3.LobbyWnd.lobby_menuback` on `BenchMarkFunctionWnd`, which is a different window.

Button and tab labels are Interlude `sysstring-e.dat` ids (Lineage2Ver413). Chat tabs are `All`, `+Trade`, `#Party`, `@Clan`, `$Alliance` (sysstring 144, 355, 188, 128, 559). Lobby buttons are `Create` (158), `Delete` (159), `Start` (160), `Re-Login` (884).

## How to re-extract

Retail client (Mac path used here):

`~/Downloads/L2_Interlude_Client/Lineage II`

or `ref/l2-interlude-client/Lineage II` in this repo (do not commit those binaries).

```bash
# 1. Interface.xdat → window JSON
#    Interlude Interface.xdat is already plain (no Lineage2Ver header).
python3 tools/ui-extract/extract_interface_xdat.py \
  "/path/to/Lineage II/system/interface.xdat" \
  -o l2-unity/Docs/ui-original \
  --sysstring /tmp/sysstring-e.dec \
  --all

# 2. Decode sysstring-e.dat (Lineage2Ver413) first, same tool already used for skillsoundgrp:
#    tools/interlude-dat/l2encdec-bin/l2encdec-1.5.0-Darwin/l2encdec \
#      -c decode -p 413 -l "…/system/sysstring-e.dat" -o /tmp/sysstring-e.dec
#    or: npx --yes l2encdec -c decode -p 413 --legacy sysstring-e.dat sysstring-e.dec
#    Decoded sysstring is a binary table (u32 count, then id + compact-int string).
#    Do not commit the decoded file; the window JSON already has resolved labels.

# 3. Inventory which textures already exist in the Unity project
python3 tools/ui-extract/inventory_textures.py \
  --docs l2-unity/Docs/ui-original \
  --assets l2-unity/Assets \
  -o l2-unity/Docs/ui-original/textures.json
```

`CharacterSelect.json` is recovered from `nwindow.dll` (functions and evidence addresses are in that file). Re-disassemble those RVAs if a later client build is used; the Interlude retail `nwindow.dll` used here is 3,825,684 bytes, PE ImageBase `0x10000000`.

`Interface.u` is Lineage2Ver111 (XOR `0xAC` after the 28-byte header). It holds UnrealScript *behavior* (`ChatWnd`, `StatusWnd`, …), not the xdat layout.

## How to read a window JSON

- `controls[]` is a parent-first flattening of the tree. Each entry has `name`, `type`, `parent`, `x`, `y`, `width`, `height`, anchor points (`anchorThisPoint` → `anchorParentPoint`, `relativeTo`), textures, and (for text) `textAlign`, `fontType`, `fontColor`, `sysstringText`.
- `x`/`y` are the xdat `anchor` offsets, not always a top-left absolute position. Interlude places a control by lining up `anchorThisPoint` on the control with `anchorParentPoint` on `relativeTo` (or the parent window), then applying `x`/`y`.
- A **negative or zero** width/height in xdat means “stretch with the parent”: typically `parentSize + thisValue` (so width `-26` grows when the window grows). Do not treat those as 26px-wide bars.
- `wndDefPos` is the default on-screen placement (`alignment` + `x`/`y` + optional width). A value of `-9999` means “unspecified / use the window’s own size”.
- Interlude `TextBox` has an integer `fontType`, not a font name (later chronicles added `fontName`). Almost every text box uses the default `-9999`. The only exception in these windows is `StatusWnd_LevelTextBox` (`fontType` 6, color `#FFB09B79`, centered).
- `raw` is the full ct0 object (including unnamed `unk*` fields) for anything the flat view omits.

## Window notes

- **StatusWnd** is 176×84 at `TOP_LEFT` (0,0). Left / center / right frame slices, level box, CP/HP/MP/Exp bars (`L2UI_CH3.PlayerStatusWnd.ps_*`), `UserName`. The right-edge texture is `ps_sizecontrol1` (the Interlude resize grip). Buff icons are a separate window, **AbnormalStatusWnd** (38×26 at `TOP_LEFT` x=176), which only contains a `StatusIcon` control — icons themselves are created at runtime.
- **TargetStatusWnd** is 176×46 at `TOP_CENTER`. Frame slices use `L2UI_CH3.SmallWnd.SmallWindow_Back*`. HP/MP bars are `L2UI_CH3.SmallWnd.HpBar` / `MpBar`. Effect / info controls live in this tree (see the JSON).
- **PetStatusWnd** and **SummonedStatusWnd** are the summon plate, and Interlude has **two of them**. Both are 176×46 at `TOP_LEFT` (0, 84) — the exact slot of PartyWnd's first member row — and both use the same `SmallWnd.SmallWindow_Back1..3` slices, `PetName` (16, 6, stretch −26×14), `barHP` (16, 19), `barMP` (16, 26), `btnBuff` (1, 6, 11×13, `L2UI_CH3.Etc.pet_button`) and a runtime `StatusIcon` tray. Neither has CP or a class icon. They differ only in the third gauge: `PetStatusWnd` (pets — wolf, dragon/hatchling/strider, baby pets) has a `BarCtrl` `barFATIGUE` (hunger, `current_feed`/`max_meal`); `SummonedStatusWnd` (servitors/summons) has a `Progress` `progFATIGUE` (`L2UI_CH3.SmallWnd.FATIGUEBAR` / `FATIGUEBAR_BACK`) for the remaining lifetime. `PetStatusWnd.uc OnShow` accepts only `GetIsPetOrSummoned() == 2` and `SummonedStatusWnd.uc OnShow` only `== 1`, so the server's summon type picks the window. The `Progress` control names its fill `barTexture` instead of `foreTexture`. There is no party-pet sub-window in Interlude: Mobius CT0's `ExPartyPetWindow*` calls are commented out in `Party.java` (that packet family arrives in CT1). `PartyWndCompact` is unrelated — it is the small **party** window for player members and does carry `ClassIcon` and `barCP`.
- **ChatWnd** is 348×187 at `BOTTOM_LEFT`. Background is four slices (`Chatting_Back1..4`). The edit box is `ChatEditBox` at (39, −6) size 303×16, type `CHAT`, max length 100. Tabs (`ChatTabCtrl`) sit on a 320×23 strip at (23, −23) with each tab **64×23**, textures `Chatting_Tab2` (normal) / `Chatting_Tab1` (selected). The tab strip background in xdat is `L2UI_CH3.Minimap.MapWnd_back_max` (yes, a minimap texture).
- **RadarMapWnd** (`RadarContainerWnd` in xdat) is a **102×102** `Radar` control at `TOP_RIGHT` (0,0). It has **no map texture**. The engine draws the compass (oriented in the world plane). `RadarWnd` is a separate 16×16 icon stack at `TOP_RIGHT` (−10, 85) with `L2UI_CH3.Radar.icon1`–`icon9`.
- **MinimapWnd** is the world map, 334×413, `L2UI_CH3.Minimap.MapBack`, map view 328×328 at (3, 51). Bottom buttons: Current Loc., Party Member, Target Loc., Enlarge Map. Top-right: Find, World Info. `MinimapWnd_Expand` is the fullscreen variant. `TownMapWnd` is the 334×354 town map (`L2UI.MinimapWnd.MinimapBack`).
- **CharacterSelect** (lobby): `NCLobbyFunctionWnd` 120×138 with `lobby_menuback`, `BOTTOM_RIGHT` (−34, −10). Buttons Create (13,20,96,23), Delete (13,45,96,23), Re-Login (13,95,96,23) using `BigButton`. `NCLobbyStartWnd` 140×49 with `lobby_startbtnback`, `BOTTOM_CENTER` (0, −10), Start button (13,10,116,31) using `BigButton2`. The char-info card is 256×108 at `TOP_LEFT` (24, 27); `select1_back` is 256×128 and is stretched to the window. HP/MP bars are 85×12 at (35,55) and (35,69); Exp bar is 206×12 at (35,83).
- **Login**: `LoginLogoWnd` is 256×256 at `TOP_CENTER` y=50 (original texture `%s_LogoTexture` / `L2Font.start_logo-k`). `NCAuthWnd` is 256×108 at `CENTER` (0, 0), background `L2UI_CH3.LoginWnd.logon_back`. Account edit (84, 20, 128, 17), password edit (84, 42, 128, 17), login button (31, 72, 96, 23), exit button (131, 72, 96, 23). `NCLoginFunctionWnd` is 120×138 at `BOTTOM_RIGHT` (−34, −62) with five 96×23 buttons at y = 8, 33, 58, 83, 107. Sysstring ids are in `Login.json`. The caption text is not decoded: `sysstring-e.dat` is still Lineage2Ver413.

## Not used yet

`Login.json` `gaps` lists what the DLL builds that Fineage does not show: the mini logo, the OTP login path (`otplogon_back`, the extra edit, `aboutotpicon`), the centered 546×425 windows in the login builder, and `NCLoginServerWnd`. Option-window checkboxes do not name a texture (`checkTexture` is undefined); the client uses `L2UI.Control.CheckBox` and `L2UI.Control.CheckBox_checked` (16×16). Two deliberate differences are recorded under `Login.json` `deviations`: the wordmark stays the Fineage logo inside the original 256×256 box, and Remember me is not an original login control. It uses that default checkbox and is placed in the 13px gap under the password edit.

## Textures already in the Unity project

`textures.json` lists every referenced Unreal name, whether a file already exists under `l2-unity/Assets`, and the path(s). `textures-missing.txt` is the missing list only. Do not commit `.utx`. Import missing textures from `systextures/L2UI_CH3.utx` and `systextures/l2ui.utx` with the same names the JSON uses.

## Textures in the Unity project

`textures-map.json` lists every Unreal texture name used by these layouts and the Unity path under `l2-unity/Assets`. `textures-missing.txt` is empty when every name is present.

New Interlude UI textures were imported at the original `.utx` USize×VSize (for example `ps_hpbar` is 8×16, `BigButton` is 128×32). Some older assets in the project were cropped to a widget size; do not recrop the originals. Non-map UI uses point filtering and no mipmaps; files under `UI/Map` follow the ImportPolicy `ui-map` rule (bilinear, uncompressed RGBA32 on Standalone).

