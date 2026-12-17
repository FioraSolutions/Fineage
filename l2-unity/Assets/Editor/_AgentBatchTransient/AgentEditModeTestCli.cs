#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>Worktree-only: run a small EditMode slice when -runTests batch args are unreliable.</summary>
public static class AgentEditModeTestCli
{
    sealed class Callback : ICallbacks
    {
        readonly string _resultsPath;
        readonly Action<ITestResultAdaptor> _finished;

        public Callback(string resultsPath, Action<ITestResultAdaptor> finished)
        {
            _resultsPath = resultsPath;
            _finished = finished;
        }

        public void RunStarted(ITestAdaptor testsToRun) { }
        public void RunFinished(ITestResultAdaptor result)
        {
            try
            {
                WriteNUnitSummary(result, _resultsPath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[AgentEditModeTestCli] could not write results: " + ex.Message);
            }
            _finished(result);
        }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
    }

    public static void Run2354Run8SliceCli()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        var fixtures = new[]
        {
            "L2StaticMeshMaterialShaderRoleEditModeTests",
            "L2Ue2MaterialChainEditModeTests",
            "LoginForestFoliageEditModeTests",
        };
        var files = new List<string>();
        for (int i = 0; i < fixtures.Length; i++)
            files.Add(Path.Combine(outDir, "TestResults-run8-" + fixtures[i] + ".xml"));

        RunFixtures(fixtures, files, 0, 0, 0);
    }

    static void RunFixtures(string[] fixtures, List<string> resultFiles, int index, int passed, int failed)
    {
        if (index >= fixtures.Length)
        {
            Debug.Log("[AgentEditModeTestCli] slice finished passed=" + passed + " failed=" + failed);
            EditorApplication.Exit(failed > 0 ? 1 : 0);
            return;
        }

        string fixture = fixtures[index];
        string resultPath = resultFiles[index];
        Debug.Log("[AgentEditModeTestCli] running " + fixture + " -> " + resultPath);
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        var filter = new Filter
        {
            testMode = TestMode.EditMode,
            groupNames = new[] { fixture },
        };
        api.RegisterCallbacks(new Callback(resultPath, root =>
        {
            CopyDefaultTestResults(resultPath);
            passed += root.PassCount;
            failed += root.FailCount;
            if (root.FailCount > 0)
            {
                Debug.LogError("[AgentEditModeTestCli] " + fixture + " failed=" + root.FailCount);
                LogFailedLeaves(root);
            }
            RunFixtures(fixtures, resultFiles, index + 1, passed, failed);
        }));
        api.Execute(new ExecutionSettings(filter));
    }

    static void CopyDefaultTestResults(string dest)
    {
        string src = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Personal),
            "Library/Application Support/DefaultCompany/L2-Unity/TestResults.xml");
        if (!File.Exists(src))
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(dest) ?? ".");
        File.Copy(src, dest, true);
    }

    static void LogFailedLeaves(ITestResultAdaptor root)
    {
        foreach (ITestResultAdaptor child in root.Children)
        {
            if (child.HasChildren)
                LogFailedLeaves(child);
            else if (child.TestStatus == TestStatus.Failed)
                Debug.LogError("[AgentEditModeTestCli] FAIL " + child.Test.FullName + ": " + child.Message);
        }
    }

    static void WriteNUnitSummary(ITestResultAdaptor root, string path)
    {
        var doc = new XDocument(
            new XElement("test-run",
                new XAttribute("testcasecount", root.Test.TestCaseCount),
                new XAttribute("passed", root.PassCount),
                new XAttribute("failed", root.FailCount),
                new XAttribute("result", root.FailCount == 0 ? "Passed" : "Failed"),
                new XElement("test-suite",
                    new XAttribute("name", root.Test.Name),
                    new XAttribute("fullname", root.Test.FullName),
                    new XAttribute("total", root.Test.TestCaseCount),
                    new XAttribute("passed", root.PassCount),
                    new XAttribute("failed", root.FailCount),
                    new XAttribute("result", root.FailCount == 0 ? "Passed" : "Failed"))));
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        doc.Save(path);
    }
}
#endif