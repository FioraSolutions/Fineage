using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>#3055 — World/Effects/DebugLine movement debug LineRenderer material and clone lifecycle.</summary>
public sealed class DebugMoveLine3055EditModeTests
{
    const string GameScenePath = "Assets/Resources/Scenes/Game.unity";
    const string DebugMoveLineMaterialPath = "Assets/Resources/Data/Debug/Materials/DebugMoveLine.mat";
    const string ExpectedShaderName = "Universal Render Pipeline/Particles/Unlit";

    Scene _openedGameScene;

    [TearDown]
    public void TearDown()
    {
        if (_openedGameScene.IsValid() && _openedGameScene.isLoaded)
            EditorSceneManager.CloseScene(_openedGameScene, removeScene: true);
    }

    [Test]
    public void Game_scene_DebugLine_has_supported_material_and_disabled_template()
    {
        OpenGameScene();

        GameObject debugLine = GameObject.FindGameObjectWithTag("DebugMove");
        Assert.IsNotNull(debugLine, "Game.unity must contain a DebugMove-tagged DebugLine host.");
        Assert.AreEqual("DebugLine", debugLine.name);

        LineRenderer template = debugLine.GetComponent<LineRenderer>();
        DrawLine drawLine = debugLine.GetComponent<DrawLine>();
        Assert.IsNotNull(template, "DebugLine must keep a template LineRenderer.");
        Assert.IsNotNull(drawLine, "DebugLine must keep DrawLine.");

        Material mat = template.sharedMaterial;
        Assert.IsNotNull(mat, "DebugLine template LineRenderer.sharedMaterial must reference " + DebugMoveLineMaterialPath + ".");
        Assert.AreEqual(ExpectedShaderName, mat.shader.name);
        Assert.IsTrue(mat.shader.isSupported, mat.shader.name);

        Assert.IsFalse(template.enabled, "Template LineRenderer must stay disabled so it never draws the magenta missing-material stub.");
    }

    [Test]
    public void DrawNewLineV2_enabled_clones_use_committed_shader_and_RemoveDebugLines_destroys_them()
    {
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(DebugMoveLineMaterialPath);
        Assert.IsNotNull(committed, DebugMoveLineMaterialPath);
        Assert.AreEqual(ExpectedShaderName, committed.shader.name);

        var host = new GameObject("DrawLine3055Host");
        try
        {
            LineRenderer template = host.AddComponent<LineRenderer>();
            template.sharedMaterial = committed;
            DrawLine drawLine = host.AddComponent<DrawLine>();

            Assert.IsFalse(template.enabled, "Awake must disable the template LineRenderer.");

            drawLine.DrawNewLineV2(42, Vector3.zero, Vector3.right, Color.red);

            LineRenderer[] clones = host.GetComponentsInChildren<LineRenderer>(includeInactive: true)
                .Where(lr => lr != template)
                .ToArray();
            Assert.AreEqual(1, clones.Length, "DrawNewLineV2 must spawn one LineRenderer clone.");
            LineRenderer clone = clones[0];
            Assert.IsTrue(clone.enabled, "Cloned LineRenderer must be enabled because Instantiate copies the disabled template.");
            Assert.IsNotNull(clone.sharedMaterial);
            Assert.AreSame(committed.shader, clone.sharedMaterial.shader);

            drawLine.DrawNewLineV2(42, Vector3.up, Vector3.up + Vector3.forward, Color.blue);
            Assert.AreEqual(2, host.GetComponentsInChildren<LineRenderer>(includeInactive: true).Length - 1);

            drawLine.RemoveDebugLines(42);
            clones = host.GetComponentsInChildren<LineRenderer>(includeInactive: true)
                .Where(lr => lr != template)
                .ToArray();
            Assert.AreEqual(0, clones.Length, "RemoveDebugLines must destroy spawned debug lines.");
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    void OpenGameScene()
    {
        _openedGameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        Assert.IsTrue(_openedGameScene.IsValid() && _openedGameScene.isLoaded, GameScenePath);
    }
}