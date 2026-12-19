using System;
using UnityEngine;

/// <summary>
/// Shared biped head-bone lookup for overhead anchors (see <see cref="L2OverheadAnchor"/>).
/// </summary>
public static class L2PawnHeadBoneResolve
{
    const int ScoreNub = -10;
    const int ScoreCanonicalHead = 20;
    const int ScoreBip01 = 5;

    public static bool TryResolve(Transform root, out Transform head)
    {
        head = null;
        if (root == null)
            return false;

        MonsterGear gear = root.GetComponent<MonsterGear>();
        if (gear == null)
            gear = root.GetComponentInChildren<MonsterGear>(true);
        if (gear != null)
        {
            Transform gearHead = gear.GetHeadBone();
            if (gearHead != null)
            {
                head = gearHead;
                return true;
            }
        }

        Animator anim = root.GetComponent<Animator>();
        if (anim == null)
            anim = root.GetComponentInChildren<Animator>(true);
        if (anim != null && anim.isHuman && anim.avatar != null)
        {
            Transform humanoidHead = anim.GetBoneTransform(HumanBodyBones.Head);
            if (humanoidHead != null)
            {
                head = humanoidHead;
                return true;
            }
        }

        return TryResolveByNameScore(root, out head);
    }

    public static int ScoreBoneName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return int.MinValue;

        int score = 0;
        if (name.IndexOf("nub", StringComparison.OrdinalIgnoreCase) >= 0)
            score += ScoreNub;
        if (name.Equals("Bip01 head", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Bip01_head", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Bip01 Head", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Bip01 head", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Head", StringComparison.OrdinalIgnoreCase))
        {
            score += ScoreCanonicalHead;
        }

        if (name.IndexOf("Bip01", StringComparison.OrdinalIgnoreCase) >= 0)
            score += ScoreBip01;

        return score;
    }

    static bool TryResolveByNameScore(Transform root, out Transform head)
    {
        head = null;
        int bestScore = int.MinValue;
        float bestY = float.NegativeInfinity;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || string.IsNullOrEmpty(t.name))
                continue;

            string name = t.name;
            if (name.IndexOf("head", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            int score = ScoreBoneName(name);
            float localY = root.InverseTransformPoint(t.position).y;
            if (score > bestScore || (score == bestScore && localY > bestY))
            {
                bestScore = score;
                bestY = localY;
                head = t;
            }
        }

        return head != null;
    }
}