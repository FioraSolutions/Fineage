using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>
/// Headless EditMode test runner for CI / agents.
/// Env FINEAGE_EDITMODE_TEST_FILTER — semicolon-separated class or full names.
/// Env FINEAGE_EDITMODE_TEST_RESULTS — optional NUnit XML path.
/// Unity -batchmode -quit -projectPath l2-unity -executeMethod FineageEditModeTestRunnerCli.RunCli
/// </summary>
public static class FineageEditModeTestRunnerCli
{
    sealed class Callbacks : ICallbacks
    {
        public bool Done;
        public int FailCount;
        public int PassCount;
        public int SkipCount;
        public readonly List<string> Failures = new List<string>();
        public readonly List<string> Passed = new List<string>();

        public void RunStarted(ITestAdaptor testsToRun) { }

        public void RunFinished(ITestResultAdaptor result)
        {
            FailCount = result.FailCount;
            PassCount = result.PassCount;
            SkipCount = result.SkipCount;
            Done = true;
        }

        public void TestStarted(ITestAdaptor test) { }

        public void TestFinished(ITestResultAdaptor result)
        {
            if (result.Test == null || result.Test.IsSuite)
                return;
            if (result.ResultState == "Failed")
                Failures.Add(result.Test.FullName + ": " + result.Message);
            else if (result.ResultState == "Passed")
                Passed.Add(result.Test.FullName);
        }
    }

    public static void RunCli()
    {
        EditorApplication.delayCall += RunAfterEditorReady;
    }

    static void RunAfterEditorReady()
    {
        string rawFilter = Environment.GetEnvironmentVariable("FINEAGE_EDITMODE_TEST_FILTER");
        string[] names = string.IsNullOrWhiteSpace(rawFilter)
            ? Array.Empty<string>()
            : rawFilter.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        var cb = new Callbacks();
        api.RegisterCallbacks(cb);

        string platform = Environment.GetEnvironmentVariable("FINEAGE_UNITY_TEST_PLATFORM");
        var filter = new Filter
        {
            testMode = string.Equals(platform, "playmode", StringComparison.OrdinalIgnoreCase)
                ? TestMode.PlayMode
                : TestMode.EditMode,
        };
        if (names.Length > 0)
            filter.testNames = names;

        api.Execute(new ExecutionSettings(filter));

        double deadline = EditorApplication.timeSinceStartup + 600.0;
        EditorApplication.update += Pump;

        void Pump()
        {
            if (cb.Done)
            {
                EditorApplication.update -= Pump;
                Finish(cb);
                return;
            }

            if (EditorApplication.timeSinceStartup > deadline)
            {
                EditorApplication.update -= Pump;
                Debug.LogError("[FineageEditModeTestRunnerCli] timed out after 600s");
                EditorApplication.Exit(2);
            }
        }
    }

    static void Finish(Callbacks cb)
    {
        string resultsPath = Environment.GetEnvironmentVariable("FINEAGE_EDITMODE_TEST_RESULTS");
        if (!string.IsNullOrWhiteSpace(resultsPath))
            WriteMinimalNunitXml(resultsPath, cb);

        Debug.Log("[FineageEditModeTestRunnerCli] passed=" + cb.PassCount + " failed=" + cb.FailCount
            + " skipped=" + cb.SkipCount);
        foreach (string line in cb.Failures)
            Debug.LogError("[FineageEditModeTestRunnerCli] " + line);

        EditorApplication.Exit(cb.FailCount > 0 ? 1 : 0);
    }

    static void WriteMinimalNunitXml(string path, Callbacks cb)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var doc = new XmlDocument();
        var testRun = doc.CreateElement("test-run");
        testRun.SetAttribute("total", (cb.PassCount + cb.FailCount + cb.SkipCount).ToString());
        testRun.SetAttribute("passed", cb.PassCount.ToString());
        testRun.SetAttribute("failed", cb.FailCount.ToString());
        testRun.SetAttribute("skipped", cb.SkipCount.ToString());
        doc.AppendChild(testRun);
        var suite = doc.CreateElement("test-suite");
        testRun.AppendChild(suite);
        foreach (string pass in cb.Passed)
        {
            var caseNode = doc.CreateElement("test-case");
            caseNode.SetAttribute("fullname", pass);
            caseNode.SetAttribute("result", "Passed");
            suite.AppendChild(caseNode);
        }
        foreach (string fail in cb.Failures)
        {
            var caseNode = doc.CreateElement("test-case");
            caseNode.SetAttribute("fullname", fail.Split(':')[0].Trim());
            caseNode.SetAttribute("result", "Failed");
            suite.AppendChild(caseNode);
        }
        doc.Save(path);
    }
}