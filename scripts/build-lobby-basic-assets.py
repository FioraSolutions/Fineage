#!/usr/bin/env python3
"""Generate Lobby_Basic.controller and wait/walk placeholder clips from Player_Basic locomotion states."""
from __future__ import annotations

import re
import textwrap
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
PLAYER_BASIC = (
    REPO / "l2-unity/Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller"
)
TEMPLATE_DIR = (
    REPO / "l2-unity/Assets/Resources/Data/Animations/Animator/_Template/Lobby/WaitPlaceholders"
)
CONTROLLER_PATH = (
    REPO / "l2-unity/Assets/Resources/Data/Animations/Animator/_Template/Lobby_Basic.controller"
)
EXISTING_CONTROLLER_META = CONTROLLER_PATH.with_suffix(".controller.meta")

WAIT_STATES = [
    "wait_hand",
    "wait_1HS",
    "wait_2HS",
    "wait_bow",
    "wait_dual",
    "wait_pole",
    "wait_fist",
]

WALK_STATES = [
    "walk_hand",
    "walk_1HS",
    "walk_2HS",
    "walk_dual",
    "walk_pole",
    "walk_bow",
    "walk_fist",
]

LOBBY_STATES = WAIT_STATES + WALK_STATES

PLAYER_STATE_WAIT_GUID = "8810b6b400a8b9a4eac757ba699e015f"
PLAYER_WALK_GUID = "0405c13ddaf88874bbff9c836f2fae22"
LOCOMOTION_STATE_BEHAVIOUR_GUIDS = (PLAYER_STATE_WAIT_GUID, PLAYER_WALK_GUID)

MINIMAL_CLIP = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!74 &7400000
AnimationClip:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  serializedVersion: 7
  m_Legacy: 0
  m_Compressed: 0
  m_UseHighQualityCurve: 1
  m_RotationCurves: []
  m_CompressedRotationCurves: []
  m_EulerCurves: []
  m_PositionCurves: []
  m_ScaleCurves: []
  m_FloatCurves: []
  m_PPtrCurves: []
  m_SampleRate: 24
  m_WrapMode: 0
  m_Bounds:
    m_Center: {{x: 0, y: 0, z: 0}}
    m_Extent: {{x: 0, y: 0, z: 0}}
  m_ClipBindingConstant:
    genericBindings: []
    pptrCurveMapping: []
  m_AnimationClipSettings:
    serializedVersion: 2
    m_AdditiveReferencePoseClip: {{fileID: 0}}
    m_AdditiveReferencePoseTime: 0
    m_StartTime: 0
    m_StopTime: 1
    m_OrientationOffsetY: 0
    m_Level: 0
    m_CycleOffset: 0
    m_HasAdditiveReferencePose: 0
    m_LoopTime: 1
    m_LoopBlend: 0
    m_LoopBlendOrientation: 0
    m_LoopBlendPositionY: 0
    m_LoopBlendPositionXZ: 0
    m_KeepOriginalOrientation: 0
    m_KeepOriginalPositionY: 1
    m_KeepOriginalPositionXZ: 0
    m_HeightFromFeet: 0
    m_Mirror: 0
  m_EditorCurves: []
  m_EulerEditorCurves: []
  m_HasGenericRootTransform: 0
  m_HasMotionFloatCurves: 0
  m_Events: []
"""

META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 7400000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_meta(path: Path, guid: str) -> None:
    meta = path.with_suffix(path.suffix + ".meta")
    if not meta.exists():
        meta.write_text(META_TEMPLATE.format(guid=guid))


def ensure_clip(name: str) -> str:
    TEMPLATE_DIR.mkdir(parents=True, exist_ok=True)
    legacy = TEMPLATE_DIR / f"Lobby_Basic.{name}.anim"
    clip_path = TEMPLATE_DIR / f"{name}.anim"
    if legacy.exists():
        legacy_meta = legacy.with_suffix(".anim.meta")
        new_meta = clip_path.with_suffix(".anim.meta")
        if clip_path.exists():
            legacy.unlink(missing_ok=True)
            legacy_meta.unlink(missing_ok=True)
        else:
            legacy.rename(clip_path)
            if legacy_meta.exists():
                legacy_meta.rename(new_meta)

    clip_path.write_text(MINIMAL_CLIP.format(name=name))
    meta_path = clip_path.with_suffix(".anim.meta")
    if meta_path.exists():
        m = re.search(r"guid: ([a-f0-9]{32})", meta_path.read_text())
        if m:
            return m.group(1)
    guid = uuid.uuid4().hex
    write_meta(clip_path, guid)
    return guid


def split_yaml_objects(text: str) -> dict[str, tuple[str, str]]:
    """Map fileID -> (unityTypeTag, objectBodyWithoutHeader)."""
    objs: dict[str, tuple[str, str]] = {}
    for match in re.finditer(
        r"--- !u!(\d+) &(-?\d+|\d+)\n(.*?)(?=\n--- !u!|\Z)", text, flags=re.DOTALL
    ):
        type_tag, file_id, body = match.group(1), match.group(2), match.group(3)
        objs[file_id] = (type_tag, body)
    return objs


def object_header(type_tag: str, file_id: str, body: str) -> str:
    return f"--- !u!{type_tag} &{file_id}\n{body}"


def state_name(body: str) -> str | None:
    m = re.search(r"^\s*m_Name: (.+)$", body, flags=re.MULTILINE)
    return m.group(1).strip() if m else None


def behaviour_file_ids(state_body: str) -> list[str]:
    section = re.search(
        r"m_StateMachineBehaviours:\n((?:  - \{fileID: -?\d+\}\n)*)", state_body
    )
    if not section:
        return []
    return re.findall(r"fileID: (-?\d+)", section.group(1))


def remap_file_id(old_id: str, mapping: dict[str, str], counter: list[int]) -> str:
    if old_id in mapping:
        return mapping[old_id]
    counter[0] -= 1
    new_id = str(counter[0])
    mapping[old_id] = new_id
    return new_id


def clone_behaviours(
    state_body: str,
    objs: dict[str, tuple[str, str]],
    mapping: dict[str, str],
    counter: list[int],
    out_parts: list[str],
) -> str:
  new_state = state_body
  ids = behaviour_file_ids(state_body)
  new_lines = []
  for old_id in ids:
    new_id = remap_file_id(old_id, mapping, counter)
    new_lines.append(f"  - {{fileID: {new_id}}}")
    _type, body = objs.get(old_id, ("", ""))
    if not body:
      continue
    cloned = body
    pname = state_name(state_body)
    if pname:
      for guid in LOCOMOTION_STATE_BEHAVIOUR_GUIDS:
        if guid in cloned:
          cloned = re.sub(
              r"parameterName: .*",
              f"parameterName: {pname}",
              cloned,
              count=1,
          )
          break
    out_parts.append(object_header("114", new_id, cloned.rstrip("\n") + "\n"))

  if new_lines:
    new_state = re.sub(
        r"m_StateMachineBehaviours:\n(?:  - \{fileID: -?\d+\}\n)*",
        "m_StateMachineBehaviours:\n" + "\n".join(new_lines) + "\n",
        state_body,
        count=1,
    )
  else:
    new_state = re.sub(
        r"m_StateMachineBehaviours:\n(?:  - \{fileID: -?\d+\}\n)*",
        "m_StateMachineBehaviours: []\n",
        state_body,
        count=1,
    )
  return new_state


def set_motion_guid(state_body: str, clip_guid: str) -> str:
    return re.sub(
        r"m_Motion: \{fileID: \d+, guid: [a-f0-9]{32}, type: \d+\}",
        f"m_Motion: {{fileID: 7400000, guid: {clip_guid}, type: 2}}",
        state_body,
        count=1,
    )


def player_state_wait_behaviour(state_name_value: str, file_id: str) -> str:
    return object_header(
        "114",
        file_id,
        textwrap.dedent(
            f"""\
            MonoBehaviour:
              m_ObjectHideFlags: 1
              m_CorrespondingSourceObject: {{fileID: 0}}
              m_PrefabInstance: {{fileID: 0}}
              m_PrefabAsset: {{fileID: 0}}
              m_GameObject: {{fileID: 0}}
              m_Enabled: 1
              m_EditorHideFlags: 0
              m_Script: {{fileID: 11500000, guid: {PLAYER_STATE_WAIT_GUID}, type: 3}}
              m_Name: 
              m_EditorClassIdentifier: 
              parameterName: {state_name_value}
            """
        ),
    )


def player_walk_speed_default(player_text: str) -> str:
    match = re.search(
        r"m_Name: walk_speed\n\s+m_Type: \d+\n\s+m_DefaultFloat: (\S+)",
        player_text,
    )
    if not match:
        raise SystemExit("Player_Basic missing walk_speed animator parameter default")
    return match.group(1)


def collect_player_states(objs: dict[str, tuple[str, str]], names: list[str]) -> dict[str, str]:
    wanted = set(names)
    player_states: dict[str, str] = {}
    for _fid, (tag, body) in objs.items():
        if tag != "1102":
            continue
        name = state_name(body)
        if name in wanted:
            player_states[name] = body
    return player_states


def build_controller(clip_guids: dict[str, str]) -> None:
    player_text = PLAYER_BASIC.read_text()
    walk_speed_default = player_walk_speed_default(player_text)
    objs = split_yaml_objects(player_text)

    player_wait = collect_player_states(objs, WAIT_STATES)
    player_walk = collect_player_states(objs, WALK_STATES)

    if "wait_hand" not in player_wait:
        raise SystemExit("Player_Basic missing wait_hand state")
    if "walk_hand" not in player_walk:
        raise SystemExit("Player_Basic missing walk_hand state")

    counter = [-4000]
    behaviour_parts: list[str] = []
    state_parts: list[str] = []
    state_ids: dict[str, str] = {}

    def add_state(
        name: str,
        source: dict[str, str],
        fallback_name: str,
        row: int,
        col: int,
    ) -> None:
        mapping = {}
        counter[0] -= 1
        new_state_id = str(counter[0])
        state_ids[name] = new_state_id

        body = source.get(name, source[fallback_name])
        body = re.sub(
            r"^\s*m_Name: .+$",
            f"  m_Name: {name}",
            body,
            count=1,
            flags=re.MULTILINE,
        )

        body = clone_behaviours(body, objs, mapping, counter, behaviour_parts)
        if name == "walk_fist" and not behaviour_file_ids(body):
            raise SystemExit(
                "walk_fist missing StateMachineBehaviours after clone from walk_hand; "
                "fix LOCOMOTION_STATE_BEHAVIOUR_GUIDS in build-lobby-basic-assets.py"
            )
        if name == "wait_fist" and not behaviour_file_ids(body):
            counter[0] -= 1
            beh_id = str(counter[0])
            beh = player_state_wait_behaviour(name, beh_id)
            behaviour_parts.append(beh)
            body = re.sub(
                r"m_StateMachineBehaviours: \[\]",
                f"m_StateMachineBehaviours:\n  - {{fileID: {beh_id}}}\n",
                body,
                count=1,
            )

        body = set_motion_guid(body, clip_guids[name])
        state_parts.append(object_header("1102", new_state_id, body.rstrip("\n") + "\n"))

    for i, name in enumerate(WAIT_STATES):
        add_state(name, player_wait, "wait_hand", row=0, col=i)
    for i, name in enumerate(WALK_STATES):
        add_state(name, player_walk, "walk_hand", row=1, col=i)

    default_state_id = state_ids["wait_hand"]
    child_lines = []
    for i, name in enumerate(WAIT_STATES):
        child_lines.append(
            f"  - serializedVersion: 1\n"
            f"    m_State: {{fileID: {state_ids[name]}}}\n"
            f"    m_Position: {{x: {i * 220}, y: 0, z: 0}}"
        )
    for i, name in enumerate(WALK_STATES):
        child_lines.append(
            f"  - serializedVersion: 1\n"
            f"    m_State: {{fileID: {state_ids[name]}}}\n"
            f"    m_Position: {{x: {i * 220}, y: 160, z: 0}}"
        )

    tail = textwrap.dedent(
        f"""\
        --- !u!1107 &-9001
        AnimatorStateMachine:
          serializedVersion: 6
          m_ObjectHideFlags: 1
          m_CorrespondingSourceObject: {{fileID: 0}}
          m_PrefabInstance: {{fileID: 0}}
          m_PrefabAsset: {{fileID: 0}}
          m_Name: Base Layer
          m_ChildStates:
        """
    )
    tail += "\n".join(child_lines)
    tail += textwrap.dedent(
        f"""
          m_ChildStateMachines: []
          m_AnyStateTransitions: []
          m_EntryTransitions: []
          m_StateMachineTransitions: {{}}
          m_StateMachineBehaviours: []
          m_AnyStatePosition: {{x: 50, y: 20, z: 0}}
          m_EntryPosition: {{x: 50, y: 120, z: 0}}
          m_ExitPosition: {{x: 800, y: 120, z: 0}}
          m_ParentStateMachinePosition: {{x: 800, y: 20, z: 0}}
          m_DefaultState: {{fileID: {default_state_id}}}
        --- !u!91 &9100000
        AnimatorController:
          m_ObjectHideFlags: 0
          m_CorrespondingSourceObject: {{fileID: 0}}
          m_PrefabInstance: {{fileID: 0}}
          m_PrefabAsset: {{fileID: 0}}
          m_Name: Lobby_Basic
          serializedVersion: 5
          m_AnimatorParameters:
          - m_Name: objectId
            m_Type: 3
            m_DefaultFloat: 0
            m_DefaultInt: 0
            m_DefaultBool: 0
            m_Controller: {{fileID: 9100000}}
          - m_Name: speed
            m_Type: 1
            m_DefaultFloat: 1
            m_DefaultInt: 0
            m_DefaultBool: 0
            m_Controller: {{fileID: 9100000}}
          - m_Name: walk_speed
            m_Type: 1
            m_DefaultFloat: {walk_speed_default}
            m_DefaultInt: 0
            m_DefaultBool: 0
            m_Controller: {{fileID: 9100000}}
          m_AnimatorLayers:
          - serializedVersion: 5
            m_Name: Base Layer
            m_StateMachine: {{fileID: -9001}}
            m_Mask: {{fileID: 0}}
            m_Motions: []
            m_Behaviours: []
            m_BlendingMode: 0
            m_SyncedLayerIndex: -1
            m_DefaultWeight: 0
            m_IKPass: 0
            m_SyncedLayerAffectsTiming: 0
            m_Controller: {{fileID: 9100000}}
        """
    )

    body = (
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
        + "".join(behaviour_parts)
        + "".join(state_parts)
        + tail
    )
    ids = re.findall(r"^--- !u!\d+ &(-?\d+)", body, flags=re.MULTILINE)
    if len(ids) != len(set(ids)):
        dupes = [x for x in ids if ids.count(x) > 1]
        raise SystemExit(f"duplicate fileID in Lobby_Basic.controller: {sorted(set(dupes))}")

    CONTROLLER_PATH.write_text(body)

    def speeds_for(names: list[str], source: dict[str, str], fallback: str) -> dict[str, str]:
        speeds = {}
        for name in names:
            body = source.get(name, source[fallback])
            m = re.search(r"^\s*m_Speed: (.+)$", body, flags=re.MULTILINE)
            speeds[name] = m.group(1).strip() if m else "?"
        return speeds

    print(
        "Lobby_Basic wait_* m_Speed from Player_Basic:",
        speeds_for(WAIT_STATES, player_wait, "wait_hand"),
    )
    print(
        "Lobby_Basic walk_* m_Speed from Player_Basic:",
        speeds_for(WALK_STATES, player_walk, "walk_hand"),
    )


def main() -> None:
    guids = {name: ensure_clip(name) for name in LOBBY_STATES}
    build_controller(guids)
    if not EXISTING_CONTROLLER_META.exists():
        EXISTING_CONTROLLER_META.write_text(
            META_TEMPLATE.format(guid=uuid.uuid4().hex).replace("7400000", "9100000")
        )
    print(f"Wrote {CONTROLLER_PATH} ({CONTROLLER_PATH.stat().st_size} bytes)")
    print(f"Placeholder clips under {TEMPLATE_DIR}")


if __name__ == "__main__":
    main()