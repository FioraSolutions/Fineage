using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class AnimNotifyPlaybackSpawnEditModeTests
{
    const string AnimRoot = "Assets/Resources/Data/Animations";
    static IEnumerable<string> RaceAnimPrefabPaths()
    {
        foreach (string path in Directory.GetFiles(AnimRoot, "*_anim_user.prefab", SearchOption.AllDirectories))
            yield return path.Replace('\\', '/');
        foreach (string path in Directory.GetFiles(AnimRoot, "*_anim_player.prefab", SearchOption.AllDirectories))
            yield return path.Replace('\\', '/');
    }

    [Test]
    public void Every_race_anim_user_and_anim_player_prefab_has_CharacterAnimationAudioHandler_on_animator_go()
    {
        int checkedPrefabs = 0;
        foreach (string assetPath in RaceAnimPrefabPaths())
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Assert.IsNotNull(prefab, "missing prefab at " + assetPath);
            Animator[] animators = prefab.GetComponentsInChildren<Animator>(true);
            Assert.IsTrue(animators.Length > 0, assetPath + " has no Animator");
            for (int i = 0; i < animators.Length; i++)
            {
                Animator animator = animators[i];
                Assert.IsNotNull(
                    animator.GetComponent<CharacterAnimationAudioHandler>(),
                    assetPath + " Animator '" + animator.gameObject.name
                    + "' must carry CharacterAnimationAudioHandler on the same GameObject as the Animator");
            }

            checkedPrefabs++;
        }

        Assert.GreaterOrEqual(checkedPrefabs, 25, "expected all committed race anim_user / anim_player prefabs");
    }

    [Test]
    public void Bare_pawn_ensure_attaches_AnimNotifyPlayback_before_start()
    {
        GameObject prototype = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Fighter/MFighter/MFighter_anim_user.prefab");
        Assert.IsNotNull(prototype, "MFighter_anim_user prefab");

        GameObject pawn = Object.Instantiate(prototype);
        try
        {
            Assert.IsNull(pawn.GetComponentInChildren<AnimNotifyPlayback>(true),
                "prefab must not carry AnimNotifyPlayback — bare-pawn ensure attaches it");
            MotionGraphAvatar.EnsureForBarePawn(pawn);
            Animator animator = pawn.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator);
            AnimNotifyPlayback notify = animator.GetComponent<AnimNotifyPlayback>();
            Assert.IsNotNull(notify, "EnsureForBarePawn must attach AnimNotifyPlayback on the Animator GameObject");
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Actor_container_instantiate_attaches_AnimNotifyPlayback_before_start()
    {
        GameObject prototype = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Animations/Fighter/MFighter/MFighter_anim_user.prefab");
        Assert.IsNotNull(prototype);

        GameObject pawn = CharacterBuilder.InstantiateActorContainer(prototype);
        try
        {
            Animator animator = pawn.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator);
            Assert.IsNotNull(animator.GetComponent<AnimNotifyPlayback>());
        }
        finally
        {
            Object.DestroyImmediate(pawn);
        }
    }
}