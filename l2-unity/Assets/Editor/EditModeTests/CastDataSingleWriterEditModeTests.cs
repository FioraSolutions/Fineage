using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Skill-flow step 4d (#2169): a pawn's <see cref="MagicCastData"/> has one author — the cast plan's timing
/// (<see cref="SkillPlanTiming"/>) applied through <see cref="Entity.ApplyCastTiming"/> by <c>SkillExecutor.ExecuteCast</c>.
/// <para>
/// The check reads the compiled IL of every method of the game assemblies (Assembly-CSharp, Fineage.*; not tests), so it
/// sees syntax, not text: an explicit or target-typed <c>new()</c> anywhere (expression body, argument, initializer) is a
/// <c>newobj MagicCastData::.ctor</c>; a call, a method group or a delegate to ApplyCastTiming/Setup is a
/// <c>call/callvirt/ldftn</c>; a member write is a <c>stfld</c> or a setter call — in any file, including a new
/// MagicCastData partial (only <see cref="MagicCastData.Setup"/> may write). Lambdas, iterators and local functions are
/// attributed to the method that declares them. A failure names Type.Method and the file:line that declares it.
/// </para>
/// <para>
/// LIMITS (what this guard does not see — a review of those is manual):
/// (1) reflection: <c>MethodInfo.Invoke</c> / <c>Activator.CreateInstance</c> / <c>FieldInfo.SetValue</c> on ApplyCastTiming,
/// Setup, the constructor or a member — no IL reference to the member exists;
/// (2) code outside the scanned assemblies: only Assembly-CSharp and Fineage.* (not *Tests) are read, so a new assembly with
/// another name is invisible until it is added to <c>Refs()</c>;
/// (3) a write through <c>ref cast.Field</c> / <c>out</c> (an address load is also how a field's own method is called);
/// (4) <c>MagicCastData</c> reached through a base class or interface the scan does not resolve to its declaring type;
/// (5) generated code outside methods (e.g. serialized Unity fields assigned by the inspector);
/// (6) assemblies not loaded in the AppDomain: <c>GetAssemblies()</c> lists only loaded ones. <c>LoadGameAssemblies()</c> loads every
/// Fineage.* assembly referenced (recursively) by the loaded game assemblies, so an unloaded Fineage.* assembly that nothing
/// references is still invisible — it is then also never executed by the game.
/// </para>
/// </summary>
public sealed class CastDataSingleWriterEditModeTests
{
    /// <summary>
    /// Writers of MagicCastData members outside <see cref="MagicCastData.Setup"/> that exist today — the tail of #2178,
    /// tracked there, not new ones. The check is an exact match, so the list is edited in lockstep with the code: removing a
    /// writer without deleting its entry fails, and so does adding a writer without an entry (it only ever shrinks by design).
    /// </summary>
    static readonly string[] KnownExternalMemberWriters =
    {
        "Entity.ApplyCastTiming::SkillId", // the skill id of the applied plan
        "EntityActionSkill.Enter::SkillId",
        "EntityActionSkill.ExecuteCreatureSkill::SpawnShotVisualsImmediately",
        "SkillVisualEffectDispatch.WithTarget::TargetObjectId",
    };

    sealed class Site
    {
        public string Owner; // Type.Method, compiler-generated code folded into its declaring method
        public string What;
        public string Key;
        public override string ToString() => Owner + " (" + Locate(Owner) + ") — " + What;
    }

    static List<(MethodBase method, OpCode op, MemberInfo target)> _refs;

    [Test]
    public void MagicCastData_is_created_only_by_the_pawn_that_owns_it()
    {
        List<Site> sites = Refs()
            .Where(r => r.op == OpCodes.Newobj && r.target is ConstructorInfo c && c.DeclaringType == typeof(MagicCastData))
            .Select(r => new Site { Owner = OwnerOf(r.method), What = "newobj MagicCastData" })
            .ToList();
        AssertExactly(sites, new[] { "Entity..ctor" },
            "MagicCastData is created once per pawn, by the Entity field initializer (Entity._castData); a second creator is a second timing author");
    }

    [Test]
    public void The_cast_timing_is_applied_only_by_SkillExecutor_ExecuteCast()
    {
        List<Site> sites = Refs()
            .Where(r => r.target is MethodInfo m && m.DeclaringType == typeof(Entity) && m.Name == nameof(Entity.ApplyCastTiming))
            .Select(r => new Site { Owner = OwnerOf(r.method), What = r.op.Name + " Entity.ApplyCastTiming" })
            .ToList();
        AssertExactly(sites, new[] { "SkillExecutor.ExecuteCast" },
            "the cast timing is applied only by SkillExecutor.ExecuteCast, once per built plan");
    }

    [Test]
    public void MagicCastData_Setup_is_called_only_by_Entity_ApplyCastTiming()
    {
        List<Site> sites = Refs()
            .Where(r => r.target is MethodInfo m && m.DeclaringType == typeof(MagicCastData) && m.Name == nameof(MagicCastData.Setup))
            .Select(r => new Site { Owner = OwnerOf(r.method), What = r.op.Name + " MagicCastData.Setup" })
            .ToList();
        AssertExactly(sites, new[] { "Entity.ApplyCastTiming" }, "MagicCastData.Setup(timing) is called only by Entity.ApplyCastTiming");
    }

    [Test]
    public void No_member_of_MagicCastData_is_written_outside_Setup_and_the_known_tail()
    {
        var sites = new List<Site>();
        foreach ((MethodBase method, OpCode op, MemberInfo target) in Refs())
        {
            string member = null;
            if ((op == OpCodes.Stfld || op == OpCodes.Stsfld) && target is FieldInfo f && f.DeclaringType == typeof(MagicCastData))
            {
                member = BackingFieldProperty(f.Name) ?? f.Name;
                if (method.DeclaringType == typeof(MagicCastData) && method.Name == "set_" + member)
                    continue; // the property's own setter; its callers are what is checked
            }
            else if (target is MethodInfo setter && setter.DeclaringType == typeof(MagicCastData) && setter.IsSpecialName &&
                     setter.Name.StartsWith("set_", StringComparison.Ordinal) && op != OpCodes.Newobj)
            {
                member = setter.Name.Substring(4);
            }

            if (member == null)
                continue;
            string owner = OwnerOf(method);
            if (owner == "MagicCastData.Setup")
                continue; // the plan timing: the author
            sites.Add(new Site { Owner = owner, What = "writes MagicCastData." + member, Key = owner + "::" + member });
        }

        string[] got = sites.Select(s => s.Key).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] want = KnownExternalMemberWriters.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(want, got,
            "MagicCastData members are written only by MagicCastData.Setup (the plan timing) plus the known #2178 tail. Found: " +
            string.Join("; ", sites.Select(s => s.ToString())));
    }

    static void AssertExactly(List<Site> sites, string[] expectedOwners, string rule)
    {
        string[] got = sites.Select(s => s.Owner).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] want = expectedOwners.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(want, got,
            rule + ". Expected exactly [" + string.Join(", ", want) + "]. Found: " +
            (sites.Count == 0 ? "nothing" : string.Join("; ", sites.Select(s => s.ToString()))));
    }

    static string BackingFieldProperty(string fieldName)
    {
        Match m = Regex.Match(fieldName, @"^<(\w+)>k__BackingField$");
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>Type.Method of the source method; compiler-generated closures/iterators/local functions folded into it.</summary>
    internal static string OwnerOf(MethodBase method)
    {
        string name = method.Name;
        Type type = method.DeclaringType;
        Match generated = Regex.Match(name, @"^<([^>]+)>");
        if (generated.Success)
            name = generated.Groups[1].Value;
        while (type != null && type.Name.StartsWith("<", StringComparison.Ordinal))
        {
            Match outer = Regex.Match(type.Name, @"^<([^>]+)>");
            if (outer.Success && outer.Groups[1].Value.Length > 0 && !generated.Success)
                name = outer.Groups[1].Value;
            type = type.DeclaringType;
        }

        if (name.StartsWith("<", StringComparison.Ordinal) || name.Length == 0)
            name = method.Name;
        return (type != null ? type.Name : "<no type>") + "." + name;
    }

    static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null))
        .GroupBy(o => o.Value)
        .ToDictionary(g => g.Key, g => g.First());

    internal static List<(MethodBase method, OpCode op, MemberInfo target)> Refs()
    {
        if (_refs != null)
            return _refs;

        LoadGameAssemblies();
        Assembly[] game = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic)
            .Where(a =>
            {
                string n = a.GetName().Name;
                return (n == "Assembly-CSharp" || n.StartsWith("Fineage.", StringComparison.Ordinal)) &&
                       !n.EndsWith("Tests", StringComparison.Ordinal);
            })
            .ToArray();
        Assert.IsTrue(game.Any(a => a == typeof(MagicCastData).Assembly),
            "the assembly of MagicCastData (" + typeof(MagicCastData).Assembly.GetName().Name + ") is not among the scanned game assemblies");

        var refs = new List<(MethodBase method, OpCode op, MemberInfo target)>();
        var unresolved = new List<string>();
        const BindingFlags All = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static |
                                 BindingFlags.Public | BindingFlags.NonPublic;
        foreach (Assembly assembly in game)
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException load)
            {
                throw new InvalidOperationException(
                    "cannot load the types of " + assembly.GetName().Name + ": " +
                    string.Join("; ", load.LoaderExceptions.Where(e => e != null).Select(e => e.Message).Distinct()));
            }

            foreach (Type type in types)
            {
                IEnumerable<MethodBase> methods = type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All));
                foreach (MethodBase method in methods)
                    Scan(method, refs, unresolved);
            }
        }

        Assert.IsEmpty(unresolved, "IL tokens that could not be resolved (the scan would be blind there): " +
                                   string.Join("; ", unresolved.Take(20)));
        _refs = refs;
        return refs;
    }

    /// <summary>
    /// The AppDomain lists only assemblies loaded so far, and a Fineage.* assembly nothing touched yet would be invisible
    /// to the scan. Every Fineage.* assembly the loaded game assemblies reference is loaded here first (recursively); one that
    /// cannot be loaded fails the test instead of being skipped.
    /// </summary>
    static void LoadGameAssemblies()
    {
        var pending = new Queue<Assembly>(AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && IsGame(a.GetName().Name)));
        // Names already loaded are seen from the start, so a reference to one of them is not loaded again (#2225).
        var seen = new HashSet<string>(pending.Select(a => a.GetName().Name), StringComparer.Ordinal);
        while (pending.Count > 0)
        {
            Assembly assembly = pending.Dequeue();
            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                if (!IsGame(reference.Name) || !seen.Add(reference.Name))
                    continue;
                Assembly loaded;
                try
                {
                    loaded = Assembly.Load(reference);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(
                        "cannot load the game assembly " + reference.Name + " referenced by " + assembly.GetName().Name +
                        " (the single-writer scan would not see it): " + e.Message);
                }
                pending.Enqueue(loaded);
            }
        }
    }

    static bool IsGame(string name) =>
        (name == "Assembly-CSharp" || name.StartsWith("Fineage.", StringComparison.Ordinal)) &&
        !name.EndsWith("Tests", StringComparison.Ordinal);

    static void Scan(MethodBase method, List<(MethodBase method, OpCode op, MemberInfo target)> refs, List<string> unresolved)
    {
        MethodBody body;
        try
        {
            body = method.GetMethodBody();
        }
        catch (Exception e)
        {
            unresolved.Add(method.DeclaringType + "." + method.Name + " body: " + e.Message);
            return;
        }

        byte[] il = body != null ? body.GetILAsByteArray() : null;
        if (il == null)
            return;

        Type[] typeArgs = method.DeclaringType != null && method.DeclaringType.IsGenericType
            ? method.DeclaringType.GetGenericArguments()
            : null;
        Type[] methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
        int i = 0;
        while (i < il.Length)
        {
            short value = il[i++];
            if (value == 0xFE)
                value = unchecked((short)(0xFE00 | il[i++]));
            if (!OpCodesByValue.TryGetValue(value, out OpCode op))
            {
                unresolved.Add(method.DeclaringType + "." + method.Name + ": unknown opcode 0x" + value.ToString("X"));
                return;
            }

            int operand = i;
            i += OperandSize(op.OperandType, il, i);
            bool member = op.OperandType == OperandType.InlineMethod || op.OperandType == OperandType.InlineField;
            if (!member)
                continue;

            int token = BitConverter.ToInt32(il, operand);
            try
            {
                MemberInfo target = method.Module.ResolveMember(token, typeArgs, methodArgs);
                refs.Add((method, op, target));
            }
            catch (Exception e)
            {
                unresolved.Add(method.DeclaringType + "." + method.Name + " " + op.Name + " 0x" + token.ToString("X8") + ": " + e.Message);
            }
        }
    }

    static int OperandSize(OperandType type, byte[] il, int at)
    {
        switch (type)
        {
            case OperandType.InlineNone: return 0;
            case OperandType.ShortInlineBrTarget:
            case OperandType.ShortInlineI:
            case OperandType.ShortInlineVar: return 1;
            case OperandType.InlineVar: return 2;
            case OperandType.InlineI8:
            case OperandType.InlineR: return 8;
            case OperandType.InlineSwitch: return 4 + 4 * BitConverter.ToInt32(il, at);
            default: return 4;
        }
    }

    /// <summary>file:line under Assets/Scripts that declares <paramref name="owner"/> (Type.Method), for the failure message.</summary>
    internal static string Locate(string owner)
    {
        int dot = owner.IndexOf('.');
        string type = owner.Substring(0, dot);
        string method = owner.Substring(dot + 1);
        string root = Path.Combine(Application.dataPath, "Scripts");
        var declaration = new Regex(method == ".ctor"
            ? @"\b(?:class\s+" + Regex.Escape(type) + @"\b|" + Regex.Escape(type) + @"\s*\()"
            : @"\b" + Regex.Escape(method) + @"\s*[\(<]");
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string[] lines = File.ReadAllLines(file);
            if (!lines.Any(l => Regex.IsMatch(l, @"\b(?:class|struct)\s+" + Regex.Escape(type) + @"\b")))
                continue;
            for (int n = 0; n < lines.Length; n++)
            {
                if (declaration.IsMatch(lines[n]))
                    return file.Substring(root.Length + 1).Replace('\\', '/') + ":" + (n + 1);
            }
        }

        return "<no declaration of " + owner + " under Assets/Scripts>";
    }
}
