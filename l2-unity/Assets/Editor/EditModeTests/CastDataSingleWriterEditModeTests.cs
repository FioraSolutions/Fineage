using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Skill-flow step 4d (#2169): a pawn's <see cref="MagicCastData"/> has one author — the cast plan's timing
/// (<see cref="SkillPlanTiming"/>) applied through <see cref="Entity.ApplyCastTiming"/> by
/// <c>SkillExecutor.ExecuteCast</c>. Before 4d a second builder (<c>SkillAnimationCastDataBuilder</c>) assembled its own
/// MagicCastData with its own SpAtk wall-time estimate; nobody called it, but it kept a second copy of the timing
/// rules alive.
/// <para>
/// The scan reads every <c>*.cs</c> under Assets/Scripts after removing comments and string/char literals (line
/// numbers kept), is whitespace tolerant, and compares EXACT locations — the allowed files are not skipped, so a
/// second creator/applier/writer next to the legitimate one is caught too. Microsoft.CodeAnalysis is not referenced by
/// the test assembly, so receivers are recognised by declaration (a variable, parameter or field declared
/// <c>MagicCastData</c>, <c>_castData</c>, a <c>var</c> taken from <c>GetMagicCastData()</c>) — a deliberate limit, not a
/// guarantee against an alias the scan cannot see. A failure names file:line.
/// </para>
/// </summary>
public sealed class CastDataSingleWriterEditModeTests
{
    const string SkillExecutorFile = "Service/NewSkillService/SkillExecutor.Helpers.cs";
    const string EntityCoreFile = "Game/Entity/Entity.Status.Core.cs";
    const string EntityHelpersFile = "Game/Entity/Entity.Status.Helpers.cs";
    const string OwnFilesPrefix = "Controller/StateMachine/AnimationSystem/Models/MagicShotModel/MagicCastData";

    /// <summary>
    /// Writers of MagicCastData members outside the plan timing that exist today — the tail of #2178, tracked there,
    /// not new ones. The list can only shrink: anything else (or a missing entry) fails.
    /// </summary>
    static readonly string[] KnownExternalFieldWriters =
    {
        "Controller/EntityAction/EntityActionSkill.CastExecute.Helpers.cs::SpawnShotVisualsImmediately",
        "Controller/EntityAction/EntityActionSkill.Enter.cs::SkillId",
        "Controller/EntityAction/SkillVisualEffectDispatch.cs::TargetObjectId",
        "Game/Entity/Entity.Status.Helpers.cs::SkillId", // ApplyCastTiming itself: the skill id of the applied plan
    };

    sealed class Source
    {
        public string Relative;
        public string Code; // comments and literals blanked, same length and line breaks as the file
        public string[] Receivers; // names declared as MagicCastData in this file
    }

    sealed class Hit
    {
        public string Relative;
        public int Line;
        public string Member;
        public string What;
        public string Key;
        public override string ToString() => Relative + ":" + Line + " in " + Member + " — " + What;
    }

    static List<Source> _sources;

    [Test]
    public void MagicCastData_is_created_only_in_the_two_places_of_the_pawn_that_owns_it()
    {
        var hits = new List<Hit>();
        var seen = new HashSet<string>();
        foreach (Source s in Sources())
        {
            string recv = ReceiverAlternation(s);
            AddCreations(s, new Regex(@"\b(?<n>new)\s+MagicCastData\b"), "new MagicCastData", hits, seen);
            AddCreations(s, new Regex(@"\bMagicCastData\s*\??\s+\w+\s*=\s*(?<n>new)\s*\("), "MagicCastData x = new()", hits, seen);
            AddCreations(s, new Regex(@"\b(?:" + recv + @")\s*=\s*(?<n>new)\s*\("), "target-typed new() into a MagicCastData", hits, seen);
            AddCreations(s, new Regex(@"(?<n>CreateInstance)\s*(?:<\s*MagicCastData\b|\(\s*typeof\s*\(\s*MagicCastData\b)"), "CreateInstance(MagicCastData)", hits, seen);
        }

        AssertExactly(
            hits,
            new[] { EntityCoreFile + "::Awake", EntityHelpersFile + "::ApplyCastTiming" },
            "MagicCastData is created only by the pawn that owns it (Entity.Awake, Entity.ApplyCastTiming); a second creator is a second timing author");
    }

    [Test]
    public void The_cast_timing_is_applied_exactly_once_by_SkillExecutor_ExecuteCast()
    {
        var hits = new List<Hit>();
        foreach (Source s in Sources())
        {
            foreach (Match m in new Regex(@"\bApplyCastTiming\b").Matches(s.Code))
            {
                string before = s.Code.Substring(Math.Max(0, m.Index - 24), Math.Min(24, m.Index));
                if (Regex.IsMatch(before, @"\bvoid\s*$"))
                    continue; // the definition
                hits.Add(MakeHit(s, m.Index, "ApplyCastTiming reference", s.Relative));
            }
        }

        AssertExactly(
            hits,
            new[] { SkillExecutorFile + "::ExecuteCast" },
            "the cast timing is applied only by SkillExecutor.ExecuteCast, once per built plan");
    }

    [Test]
    public void MagicCastData_Setup_has_one_call_site_the_pawn_apply()
    {
        var hits = new List<Hit>();
        var seen = new HashSet<string>();
        foreach (Source s in Sources())
        {
            if (s.Relative.StartsWith(OwnFilesPrefix, StringComparison.Ordinal))
                continue;
            string recv = ReceiverAlternation(s);
            string[] patterns =
            {
                @"\b(?:" + recv + @")\s*\.\s*(?<n>Setup)\s*\(",
                @"GetMagicCastData\s*\(\s*\)\s*\.\s*(?<n>Setup)\s*\(",
                @"\.\s*(?<n>Setup)\s*\(\s*[\w.]*[Tt]iming\b[\w.]*\s*\)",
            };
            foreach (string pattern in patterns)
                AddCreations(s, new Regex(pattern), "MagicCastData.Setup(timing)", hits, seen);
        }

        AssertExactly(
            hits,
            new[] { EntityHelpersFile + "::ApplyCastTiming" },
            "MagicCastData.Setup(timing) is called only by Entity.ApplyCastTiming");
    }

    [Test]
    public void No_member_of_MagicCastData_is_written_outside_the_known_tail()
    {
        string[] members = typeof(MagicCastData)
            .GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name)
            .Concat(typeof(MagicCastData).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetSetMethod(true) != null).Select(p => p.Name))
            .Distinct().ToArray();
        Assert.Greater(members.Length, 0, "reflection found no members on MagicCastData");
        string names = string.Join("|", members.Select(Regex.Escape));
        const string AssignOp = @"(?:=(?!=)|\+=|-=|\*=|/=|%=|&=|\|=|\^=|<<=|>>=|\+\+|--)";

        var hits = new List<Hit>();
        var seen = new HashSet<string>();
        foreach (Source s in Sources())
        {
            if (s.Relative.StartsWith(OwnFilesPrefix, StringComparison.Ordinal))
                continue;
            string recv = ReceiverAlternation(s) + @"|GetMagicCastData\s*\(\s*\)";
            string[] patterns =
            {
                @"\b(?:" + recv + @")\s*\.\s*(?<n>" + names + @")\s*" + AssignOp,
                @"(?:\+\+|--)\s*(?:" + recv + @")\s*\.\s*(?<n>" + names + @")\b",
                @"\b(?:ref|out)\s+(?:" + recv + @")\s*\.\s*(?<n>" + names + @")\b",
            };
            foreach (string pattern in patterns)
            {
                foreach (Match m in new Regex(pattern).Matches(s.Code))
                {
                    Group n = m.Groups["n"];
                    if (!seen.Add(s.Relative + "@" + n.Index))
                        continue;
                    Hit hit = MakeHit(s, n.Index, "writes MagicCastData." + n.Value, s.Relative + "::" + n.Value);
                    hits.Add(hit);
                }
            }
        }

        string[] got = hits.Select(h => h.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] want = KnownExternalFieldWriters.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(
            want, got,
            "MagicCastData members are written only by the plan timing (MagicCastData.Setup) plus the known #2178 tail. " +
            "Found: " + string.Join("; ", hits.Select(h => h.ToString())));
    }

    [Test]
    public void The_scanner_ignores_comments_and_literals_and_keeps_code_and_line_numbers()
    {
        string source =
            "/* new MagicCastData() */ var s = \"x.ApplyCastTiming(\"; // y.ApplyCastTiming(\n" +
            "var t = @\"a \"\"new MagicCastData\"\" b\"; char q = '\"';\n" +
            "e . ApplyCastTiming (id, timing); var c = new   MagicCastData ();\n" +
            "MagicCastData d = new ();";
        string blank = Blank(source);

        Assert.AreEqual(source.Length, blank.Length, "length is kept, so indexes are the file's indexes");
        Assert.AreEqual(3, blank.Count(ch => ch == '\n'), "line breaks are kept");
        Assert.AreEqual(1, Regex.Matches(blank, @"\bApplyCastTiming\b").Count, "only the code reference stays: not the comment, not the string");
        Assert.AreEqual(1, Regex.Matches(blank, @"\bnew\s+MagicCastData\b").Count, "whitespace-tolerant, and not the comment or the verbatim string");
        Assert.AreEqual(1, Regex.Matches(blank, @"\bMagicCastData\s*\??\s+\w+\s*=\s*new\s*\(").Count, "target-typed new() is seen");
    }

    static void AddCreations(Source s, Regex regex, string what, List<Hit> hits, HashSet<string> seen)
    {
        foreach (Match m in regex.Matches(s.Code))
        {
            Group n = m.Groups["n"];
            if (!seen.Add(s.Relative + "@" + n.Index))
                continue;
            hits.Add(MakeHit(s, n.Index, what, null));
        }
    }

    static void AssertExactly(List<Hit> hits, string[] expectedFileMember, string rule)
    {
        string[] got = hits.Select(h => h.Relative + "::" + h.Member).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] want = expectedFileMember.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(
            want, got,
            rule + ". Expected exactly [" + string.Join(", ", want) + "]. Found: " +
            (hits.Count == 0 ? "nothing" : string.Join("; ", hits.Select(h => h.ToString()))));
    }

    static Hit MakeHit(Source s, int index, string what, string key)
    {
        int line = 1;
        for (int i = 0; i < index && i < s.Code.Length; i++)
        {
            if (s.Code[i] == '\n')
                line++;
        }

        string member = "<no member>";
        foreach (Match m in MemberDeclaration.Matches(s.Code))
        {
            if (m.Index >= index)
                break;
            member = m.Groups[1].Value;
        }

        return new Hit { Relative = s.Relative, Line = line, Member = member, What = what, Key = key };
    }

    /// <summary>The first line of a method/constructor/property declaration with an access modifier; its name is group 1.</summary>
    static readonly Regex MemberDeclaration =
        new Regex(@"^[ \t]*(?:public|private|internal|protected)[^\n;=]*?\b(\w+)\s*\(", RegexOptions.Multiline);

    static string ReceiverAlternation(Source s)
    {
        return string.Join("|", s.Receivers.Select(Regex.Escape));
    }

    static List<Source> Sources()
    {
        if (_sources != null)
            return _sources;

        string root = Path.Combine(Application.dataPath, "Scripts");
        Assert.IsTrue(Directory.Exists(root), "Assets/Scripts not found at " + root);
        var list = new List<Source>();
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string code = Blank(File.ReadAllText(file));
            var receivers = new HashSet<string> { "_castData" };
            foreach (Match m in Regex.Matches(code, @"\bMagicCastData\s*\??\s+(\w+)\s*(?:=|;|,|\)|\{|=>)"))
                receivers.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(code, @"\bvar\s+(\w+)\s*=[^;]*GetMagicCastData\s*\("))
                receivers.Add(m.Groups[1].Value);
            list.Add(new Source
            {
                Relative = file.Substring(root.Length + 1).Replace('\\', '/'),
                Code = code,
                Receivers = receivers.ToArray(),
            });
        }

        _sources = list;
        return list;
    }

    /// <summary>
    /// Source text with comments, string literals and char literals replaced by spaces. Line breaks and length are kept,
    /// so an index in the result is the same index (and line) in the file.
    /// </summary>
    internal static string Blank(string text)
    {
        char[] o = text.ToCharArray();
        int n = o.Length;
        int i = 0;
        while (i < n)
        {
            char c = o[i];
            if (c == '/' && i + 1 < n && o[i + 1] == '/')
            {
                while (i < n && o[i] != '\n')
                    o[i++] = ' ';
                continue;
            }

            if (c == '/' && i + 1 < n && o[i + 1] == '*')
            {
                o[i++] = ' ';
                o[i++] = ' ';
                while (i < n && !(o[i] == '*' && i + 1 < n && o[i + 1] == '/'))
                    BlankChar(o, i++);
                if (i < n) o[i++] = ' ';
                if (i < n) o[i++] = ' ';
                continue;
            }

            if (c == '\'')
            {
                int close = -1;
                for (int k = i + 1; k < n && k <= i + 10; k++)
                {
                    if (o[k] == '\\') { k++; continue; }
                    if (o[k] == '\'') { close = k; break; }
                    if (o[k] == '\n') break;
                }

                if (close > 0)
                {
                    for (int k = i + 1; k < close; k++)
                        o[k] = ' ';
                    i = close + 1;
                    continue;
                }

                i++;
                continue;
            }

            if (c == '"')
            {
                bool verbatim = (i > 0 && o[i - 1] == '@') || (i > 1 && o[i - 1] == '$' && o[i - 2] == '@');
                if (i + 2 < n && o[i + 1] == '"' && o[i + 2] == '"')
                {
                    i += 3;
                    while (i + 2 < n && !(o[i] == '"' && o[i + 1] == '"' && o[i + 2] == '"'))
                        BlankChar(o, i++);
                    i += 3;
                    continue;
                }

                i++;
                while (i < n)
                {
                    if (!verbatim && o[i] == '\\' && i + 1 < n)
                    {
                        BlankChar(o, i++);
                        BlankChar(o, i++);
                        continue;
                    }

                    if (o[i] == '"')
                    {
                        if (verbatim && i + 1 < n && o[i + 1] == '"')
                        {
                            o[i++] = ' ';
                            o[i++] = ' ';
                            continue;
                        }

                        break;
                    }

                    BlankChar(o, i++);
                }

                i++;
                continue;
            }

            i++;
        }

        return new string(o);
    }

    static void BlankChar(char[] o, int i)
    {
        if (o[i] != '\n' && o[i] != '\r')
            o[i] = ' ';
    }
}
