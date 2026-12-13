using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Skill-flow step 4d (#2169): a pawn's <see cref="MagicCastData"/> has one author — the cast plan's timing
/// (<see cref="SkillPlanTiming"/>) applied through <see cref="Entity.ApplyCastTiming"/>. Before 4d a second builder
/// (<c>SkillAnimationCastDataBuilder</c>, fed by <c>EffectManager.PlayEffectSyncedToSkillAnimation</c>) assembled its own
/// MagicCastData with its own SpAtk wall-time estimate; nobody called it any more, but it kept a second copy of
/// the timing rules alive. These tests fail naming the file when a second creator or a second applier appears.
/// </summary>
public sealed class CastDataSingleWriterEditModeTests
{
    static readonly string[] CreatorsOfMagicCastData =
    {
        "Game/Entity/Entity.Status.Core.cs",
        "Game/Entity/Entity.Status.Helpers.cs",
    };

    static readonly string[] AppliersOfCastTiming =
    {
        "Service/NewSkillService/SkillExecutor.Helpers.cs", // the one caller: the executor, once per built plan
    };

    [Test]
    public void MagicCastData_is_created_only_by_the_pawn_that_owns_it()
    {
        List<string> offenders = FilesContaining("new MagicCastData(", CreatorsOfMagicCastData);
        Assert.IsEmpty(offenders,
            "a second MagicCastData builder (own timing copy) under Assets/Scripts; the plan timing is the only author: " +
            string.Join(", ", offenders));
    }

    [Test]
    public void The_cast_timing_is_applied_only_by_the_skill_executor()
    {
        List<string> offenders = FilesContaining(".ApplyCastTiming(", AppliersOfCastTiming);
        Assert.IsEmpty(offenders,
            "a second applier of the cast timing under Assets/Scripts (SkillExecutor.ExecuteCast is the one): " +
            string.Join(", ", offenders));
    }

    static List<string> FilesContaining(string needle, string[] allowedRelativeToScripts)
    {
        string root = Path.Combine(Application.dataPath, "Scripts");
        Assert.IsTrue(Directory.Exists(root), "Assets/Scripts not found at " + root);

        var allowed = new HashSet<string>(allowedRelativeToScripts);
        var offenders = new List<string>();
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string relative = file.Substring(root.Length + 1).Replace('\\', '/');
            if (allowed.Contains(relative))
                continue;
            foreach (string line in File.ReadLines(file))
            {
                string code = line.TrimStart();
                if (code.StartsWith("//") || !code.Contains(needle))
                    continue;
                offenders.Add(relative);
                break;
            }
        }

        return offenders;
    }
}
