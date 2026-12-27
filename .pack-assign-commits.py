#!/usr/bin/env python3
"""Assign each packaged path to a commit bucket (priority order)."""
import subprocess
from pathlib import Path

WT = Path("/private/tmp/fineage-wt-local-pack")

BUCKETS = {
    "skill_cast": {
        "l2-unity/Assets/Editor/EditModeTests/CasterAudioChannelsEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/CasterAudioChannelsEditModeTests.cs.meta",
        "l2-unity/Assets/Editor/EditModeTests/SkillCastRowsImpactOrderEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/SkillCastRowsImpactOrderEditModeTests.cs.meta",
        "l2-unity/Assets/Editor/EditModeTests/ZoneSessionAudioEditModeTests.cs",
        "l2-unity/Assets/Scripts/Audio/AudioPacketServices.Bridge.cs",
        "l2-unity/Assets/Scripts/Audio/AudioService.Channels.cs",
        "l2-unity/Assets/Scripts/Audio/AudioService.ClipPlay.cs",
        "l2-unity/Assets/Scripts/Audio/AudioService.ZoneSession.cs",
        "l2-unity/Assets/Scripts/Audio/AudioService.cs",
        "l2-unity/Assets/Scripts/Audio/CasterAudioChannels.cs",
        "l2-unity/Assets/Scripts/Audio/CasterAudioChannels.cs.meta",
        "l2-unity/Assets/Scripts/Audio/MagicSkillPresentation.Helpers.cs",
        "l2-unity/Assets/Scripts/Audio/SkillCastSound.Helpers.cs",
        "l2-unity/Assets/Scripts/Audio/SkillCastSound.Play.Core.cs",
        "l2-unity/Assets/Scripts/Audio/SkillCastSound.ThrowVoice.cs",
        "l2-unity/Assets/Scripts/Audio/SkillCastSound.Voice.Core.cs",
        "l2-unity/Assets/Scripts/Audio/SkillCastSound.VoiceLoad.Core.cs",
        "l2-unity/Assets/Scripts/Audio/SkillCastSound.WeaponCharge.cs",
        "l2-unity/Assets/Scripts/Service/NewSkillService/ExecutionPlan/SkillCastPipeline.cs",
        "l2-unity/Assets/Scripts/Service/NewSkillService/ExecutionPlan/SkillCastState.cs",
    },
    "attack_shot": {
        "l2-unity/Assets/Editor/EditModeTests/AttackClipInterruptEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/AttackClipInterruptEditModeTests.cs.meta",
        "l2-unity/Assets/Scripts/Game/Manager/HitManager/HitManager.RemoteApply.Helpers.cs",
    },
    "wait_hand": {
        "l2-unity/Assets/Editor/EditModeTests/PlayerWaitHandClipEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/PlayerWaitHandClipEditModeTests.cs.meta",
        "l2-unity/Assets/Resources/Data/Animations/Animator/Player/MElf.overrideController",
        "l2-unity/Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller",
        "l2-unity/Assets/Scripts/Fineage.Game/Anim/PlayerLocomotionBodyCatalog.cs",
    },
    "anim_notify_2969": {
        "l2-unity/Assets/Editor/EditModeTests/AnimNotifyPlaybackSpawnEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/AnimNotifyPlaybackSpawnEditModeTests.cs.meta",
        "l2-unity/Assets/Scripts/Audio/AnimNotifyPlayback.cs",
        "l2-unity/Assets/Scripts/Audio/Animation/BaseAnimationAudioHandler.cs",
        "l2-unity/Assets/Scripts/Combat/TargetRelation.cs",
        "l2-unity/Assets/Scripts/Combat/TargetRelation.cs.meta",
        "l2-unity/Assets/Scripts/Game/Entity/Entity.ViewerRelation.cs",
        "l2-unity/Assets/Scripts/Game/Entity/Entity.ViewerRelation.cs.meta",
        "l2-unity/Assets/Scripts/Game/Entity/UserEntity.Lifecycle.Core.cs",
        "l2-unity/Assets/Scripts/Game/Spawn/PlayerIdleAnimationBootstrap.cs",
        "l2-unity/Assets/Scripts/Game/Spawn/EntitySpawnShared.PlayerAnimation.cs",
        "l2-unity/Assets/Editor/EditModeTests/TargetRelationEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/TargetRelationEditModeTests.cs.meta",
        "l2-unity/Assets/Editor/EditModeTests/LocomotionStateCatalogEditModeTests.cs",
        "l2-unity/Assets/Editor/EditModeTests/LocomotionStateCatalogEditModeTests.cs.meta",
        "l2-unity/Assets/Scripts/Animation/LocomotionStateCatalog.cs",
        "l2-unity/Assets/Scripts/Animation/LocomotionStateCatalog.cs.meta",
    },
    "gesture_owner": {
        "l2-unity/Assets/Scripts/Animation/BaseAnimationController.Gesture.cs",
        "l2-unity/Assets/Scripts/Animation/BaseAnimationController.Gesture.cs.meta",
        "l2-unity/Assets/Editor/EditModeTests/PlayerSocialAnimatorEditModeTests.cs",
        "l2-unity/Assets/Editor/L2PlayerSocial01Controller.cs",
        "l2-unity/Assets/Scripts/Controller/EntityAction/PlayerSocialAnimApply.cs",
        "l2-unity/Assets/Scripts/Animation/Player/PostureClipTiming.cs",
        "l2-unity/Assets/Editor/EditModeTests/SocialGraphOverrideEditModeTests.cs",
        "l2-unity/Assets/Scripts/Fineage.Game/Action/InterludeSocialAnimationCatalog.cs",
    },
}

COMMIT_ORDER = [
    "motion_graph",
    "gesture_owner",
    "anim_notify_2969",
    "wait_hand",
    "skill_cast",
    "attack_shot",
]

priority = []
for name in ["skill_cast", "attack_shot", "wait_hand", "anim_notify_2969", "gesture_owner"]:
    priority.extend(BUCKETS[name])
claimed = set(priority)

out = subprocess.check_output(["git", "status", "--porcelain"], cwd=WT, text=True)
paths = []
for line in out.splitlines():
    line = line.rstrip()
    if not line:
        continue
    p = line[3:].strip()
    if " -> " in p:
        p = p.split(" -> ", 1)[1]
    xy = line[:2]
    paths.append((xy, p))

assign = {k: [] for k in COMMIT_ORDER}
for xy, p in paths:
    if p in claimed:
        for bucket, files in BUCKETS.items():
            if p in files:
                assign[bucket].append((xy, p))
                break
    else:
        assign["motion_graph"].append((xy, p))

for name in COMMIT_ORDER:
    print(f"{name}: {len(assign[name])}")
    Path(f"/tmp/fineage-commit-{name}.txt").write_text(
        "\n".join(p for _, p in assign[name]) + "\n"
    )