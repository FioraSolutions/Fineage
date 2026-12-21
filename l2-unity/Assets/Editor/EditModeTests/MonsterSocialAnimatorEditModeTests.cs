using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>#2212: Monster_Basic must expose the shared social01 gesture state like Npc_Basic.</summary>
public sealed class MonsterSocialAnimatorEditModeTests
{
    const string MonsterBasicPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    [Test]
    public void Monster_Basic_contains_social01_state_with_placeholder_motion()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MonsterBasicPath);
        Assert.NotNull(controller, MonsterBasicPath);

        AnimatorState state = controller.layers[0].stateMachine.states
            .Select(s => s.state)
            .FirstOrDefault(s => s != null && s.name == InterludeSocialAnimationCatalog.SocialAnimatorStateName);

        Assert.NotNull(state, "social01 state on Monster_Basic");
        Assert.NotNull(state.motion, "social01 motion");
        Assert.IsTrue(
            state.motion.name.IndexOf(InterludeSocialAnimationCatalog.MonsterSocialPlaceholderClipName,
                System.StringComparison.OrdinalIgnoreCase) >= 0
            || state.motion.name.IndexOf(InterludeSocialAnimationCatalog.PlaceholderClipNameFragment,
                System.StringComparison.OrdinalIgnoreCase) >= 0,
            "template social motion is the Monster_Basic placeholder slot");
        Assert.IsTrue(
            state.behaviours.Any(b => b != null && b.GetType().Name == "MonsterStateSocial"),
            "MonsterStateSocial behaviour on social01");
    }
}