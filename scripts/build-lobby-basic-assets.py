#!/usr/bin/env python3
"""Generate Lobby_Basic.controller and named wait placeholder AnimationClips."""
from __future__ import annotations

import textwrap
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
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
    file_name = f"Lobby_Basic.{name}.anim"
    clip_path = TEMPLATE_DIR / file_name
    clip_path.write_text(MINIMAL_CLIP.format(name=name))
    meta_path = clip_path.with_suffix(".anim.meta")
    if meta_path.exists():
        import re

        m = re.search(r"guid: ([a-f0-9]{32})", meta_path.read_text())
        if m:
            return m.group(1)
    guid = uuid.uuid4().hex
    write_meta(clip_path, guid)
    return guid


def state_block(state_id: int, name: str, guid: str) -> str:
    return textwrap.dedent(
        f"""\
        --- !u!1102 &{state_id}
        AnimatorState:
          serializedVersion: 6
          m_ObjectHideFlags: 1
          m_CorrespondingSourceObject: {{fileID: 0}}
          m_PrefabInstance: {{fileID: 0}}
          m_PrefabAsset: {{fileID: 0}}
          m_Name: {name}
          m_Speed: 1
          m_CycleOffset: 0
          m_Transitions: []
          m_StateMachineBehaviours: []
          m_Position: {{x: 50, y: 50, z: 0}}
          m_IKOnFeet: 0
          m_WriteDefaultValues: 1
          m_Mirror: 0
          m_SpeedParameterActive: 0
          m_MirrorParameterActive: 0
          m_CycleOffsetParameterActive: 0
          m_TimeParameterActive: 0
          m_Motion: {{fileID: 7400000, guid: {guid}, type: 2}}
          m_Tag: 
          m_SpeedParameter: 
          m_MirrorParameter: 
          m_CycleOffsetParameter: 
          m_TimeParameter: 
        """
    )


def build_controller(state_guids: dict[str, str]) -> None:
    state_ids = {name: -(1000 + i) for i, name in enumerate(WAIT_STATES)}
    default_state = state_ids["wait_hand"]
    child_lines = []
    for i, name in enumerate(WAIT_STATES):
        sid = state_ids[name]
        child_lines.append(
            f"  - serializedVersion: 1\n"
            f"    m_State: {{fileID: {sid}}}\n"
            f"    m_Position: {{x: {i * 220}, y: 0, z: 0}}"
        )

    states_yaml = "".join(state_block(state_ids[n], n, state_guids[n]) for n in WAIT_STATES)

    body = (
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
        + states_yaml
        + textwrap.dedent(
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
        + "\n".join(child_lines)
        + textwrap.dedent(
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
              m_DefaultState: {{fileID: {default_state}}}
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
    )
    CONTROLLER_PATH.write_text(body)


def main() -> None:
    guids = {name: ensure_clip(name) for name in WAIT_STATES}
    build_controller(guids)
    if not EXISTING_CONTROLLER_META.exists():
        EXISTING_CONTROLLER_META.write_text(
            META_TEMPLATE.format(guid=uuid.uuid4().hex).replace("7400000", "9100000")
        )
    print(f"Wrote {CONTROLLER_PATH} ({CONTROLLER_PATH.stat().st_size} bytes)")
    print(f"Placeholder clips under {TEMPLATE_DIR}")


if __name__ == "__main__":
    main()