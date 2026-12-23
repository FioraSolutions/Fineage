using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

/// <summary>
/// Mirrors <c>scripts/check-runtime-repo-paths.py</c> for EditMode coverage when Unity CI is narrowed.
/// </summary>
internal static class StandaloneRuntimeRepoPathGuard
{
    static readonly Regex[] Forbidden =
    {
        new Regex(@"Application\.dataPath.*\.\./.*(?:docs|Docs|interlude-ref|ref/)", RegexOptions.IgnoreCase),
        new Regex(@"Path\.Combine\s*\(\s*Application\.dataPath\s*,\s*""\.\.", RegexOptions.IgnoreCase),
        new Regex(@"""\.\./docs/", RegexOptions.IgnoreCase),
        new Regex(@"""docs/interlude-ref", RegexOptions.IgnoreCase),
        new Regex(@"""Docs/interlude-ref", RegexOptions.IgnoreCase),
        new Regex(@"Directory\.GetCurrentDirectory\s*\(", RegexOptions.IgnoreCase),
    };

    static readonly string[] SkipDirs = { "Editor", "Tests", "Tools" };

    public static List<string> ScanScriptsRoot(string scriptsRoot)
    {
        var violations = new List<string>();
        if (!Directory.Exists(scriptsRoot))
            return violations;

        foreach (string file in Directory.EnumerateFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
        {
            string relative = file.Substring(scriptsRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            foreach (string skip in SkipDirs)
            {
                if (relative.StartsWith(skip + Path.DirectorySeparatorChar)
                    || relative.StartsWith(skip + Path.AltDirectorySeparatorChar))
                    goto nextFile;
            }

            if (relative.Replace('\\', '/').StartsWith("Fineage.Domain/World/", System.StringComparison.Ordinal))
                continue;

            ScanFile(file, violations);
            nextFile: ;
        }

        return violations;
    }

    static void ScanFile(string path, List<string> violations)
    {
        bool inBlock = false;
        int editorIfDepth = 0;
        int lineNo = 0;
        foreach (string raw in File.ReadAllLines(path))
        {
            lineNo++;
            string line = raw.Trim();
            if (inBlock)
            {
                if (line.Contains("*/"))
                    inBlock = false;
                continue;
            }

            if (line.StartsWith("/*"))
            {
                inBlock = !line.Contains("*/");
                continue;
            }

            if (line.StartsWith("*"))
                continue;

            if ((line.StartsWith("#if") || line.StartsWith("#elif")) && line.Contains("UNITY_EDITOR"))
            {
                editorIfDepth++;
                continue;
            }

            if (line.StartsWith("#endif"))
            {
                if (editorIfDepth > 0)
                    editorIfDepth--;
                continue;
            }

            if (editorIfDepth > 0)
                continue;

            string code = StripLineComment(raw);
            foreach (Regex pattern in Forbidden)
            {
                if (!pattern.IsMatch(code))
                    continue;
                violations.Add(path + ":" + lineNo + ": " + raw.Trim());
                break;
            }
        }
    }

    static string StripLineComment(string line)
    {
        bool inString = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                inString = !inString;
                continue;
            }

            if (!inString && c == '/' && i + 1 < line.Length && line[i + 1] == '/')
                return line.Substring(0, i);
        }

        return line;
    }
}