using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Refs #1841: TargetStatusWnd top-left anchor survives target/expand transitions and drag restore.</summary>
public sealed class TargetWindowAnchor1841EditModeTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const int LocalObjectId = 52_001;
    const float PanelW = 1280f;
    const float PanelH = 720f;

    GameObject _go;
    TargetWindow _window;
    VisualElement _host;
    IPanel _panel;
    PanelSettings _panelSettings;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
        ClearPrefs();
    }

    [TearDown]
    public void TearDown()
    {
        ClearPrefs();
        if (_host != null)
            _host.RemoveFromHierarchy();
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    static void ClearPrefs()
    {
        PlayerPrefs.DeleteKey(TargetWindow.PrefLeft);
        PlayerPrefs.DeleteKey(TargetWindow.PrefTop);
    }

    [Test]
    public void Monster_player_expanded_monster_keeps_identical_screen_position()
    {
        EnsureBuilt();
        Bind(TargetKind.Mob);
        Vector2 mobPos = TopLeft(_window);
        Assert.AreEqual(46f, WindowEle(_window).resolvedStyle.height, 0.5f, "precondition: mob compact height");

        Bind(TargetKind.Player, expanded: true);
        Vector2 playerPos = TopLeft(_window);
        Assert.AreEqual(76f, WindowEle(_window).resolvedStyle.height, 0.5f, "expanded player plate height");
        Assert.AreEqual(mobPos.x, playerPos.x, 0.5f, "expanded player must not shift X");
        Assert.AreEqual(mobPos.y, playerPos.y, 0.5f, "pledge rows must not shift Y");

        Bind(TargetKind.Mob);
        Vector2 mobAgain = TopLeft(_window);
        Assert.AreEqual(mobPos.x, mobAgain.x, 0.5f);
        Assert.AreEqual(mobPos.y, mobAgain.y, 0.5f);
    }

    [Test]
    public void Dragged_position_survives_target_transitions_and_rebuild()
    {
        EnsureBuilt();
        Bind(TargetKind.Mob);
        PlayerPrefs.SetFloat(TargetWindow.PrefLeft, 400f);
        PlayerPrefs.SetFloat(TargetWindow.PrefTop, 120f);
        SetPrivate(_window, "_prefsLoaded", false);
        SetPrivate(_window, "_hasSavedTopLeft", false);
        _window.ApplyScreenPosition();
        Vector2 dragged = TopLeft(_window);

        Bind(TargetKind.Player, expanded: true);
        Assert.AreEqual(dragged.x, TopLeft(_window).x, 0.5f);
        Assert.AreEqual(dragged.y, TopLeft(_window).y, 0.5f);

        Bind(TargetKind.Mob);
        Assert.AreEqual(dragged.x, TopLeft(_window).x, 0.5f);
        Assert.AreEqual(dragged.y, TopLeft(_window).y, 0.5f);

        Object.DestroyImmediate(_go);
        _go = new GameObject("TargetWindowAnchorRebuild");
        _window = _go.AddComponent<TargetWindow>();
        EnsureBuilt();
        Assert.AreEqual(dragged.x, TopLeft(_window).x, 0.5f, "rebuild restores saved drag");
        Assert.AreEqual(dragged.y, TopLeft(_window).y, 0.5f);
    }

    [Test]
    public void Right_edge_drag_clamps_display_on_expand_without_overwriting_saved_prefs()
    {
        const float savedLeft = 1200f;
        const float savedTop = 8f;
        PlayerPrefs.SetFloat(TargetWindow.PrefLeft, savedLeft);
        PlayerPrefs.SetFloat(TargetWindow.PrefTop, savedTop);
        EnsureBuilt();

        VisualElement ele = WindowEle(_window);
        float clampedLeft = ele.style.left.value.value;
        Assert.AreEqual(1104f, clampedLeft, 0.5f, "176px plate at 1280px panel clamps to x=1104");
        Assert.AreEqual(savedLeft, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f);

        Bind(TargetKind.Player, expanded: true);
        ForceLayout();
        Rect bounds = ele.worldBound;
        Assert.LessOrEqual(bounds.xMax, PanelW + 0.5f, "expanded window stays fully on screen");
        Assert.GreaterOrEqual(bounds.xMin, -0.5f);
        Assert.AreEqual(savedLeft, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f, "clamp must not rewrite prefs");
    }

    [Test]
    public void Default_extracted_slot_is_top_center_before_any_drag()
    {
        EnsureBuilt();
        VisualElement ele = WindowEle(_window);
        Assert.AreEqual(552f, ele.style.left.value.value, 0.5f, "TOP_CENTER 176px @ 1280 → left=552");
        Assert.AreEqual(0f, ele.style.top.value.value, 0.01f);
        Assert.AreEqual(new Translate(0f, 0f), ele.style.translate.value, "top-left path clears percent translate");
    }

    void EnsureBuilt()
    {
        if (_panel == null)
        {
            System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            MethodInfo createEditorPanel = panelType.GetMethod(
                "CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            _panelSettings.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
            _panel.visualTree.style.width = PanelW;
            _panel.visualTree.style.height = PanelH;
            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
            if (!_panel.visualTree.styleSheets.Contains(sheet))
                _panel.visualTree.styleSheets.Add(sheet);
        }

        _host = new VisualElement { name = "TargetAnchorHost" };
        _host.style.width = PanelW;
        _host.style.height = PanelH;
        _panel.visualTree.Add(_host);

        if (_go == null)
        {
            _go = new GameObject("TargetWindowAnchor1841");
            _window = _go.AddComponent<TargetWindow>();
        }

        _window.BuildForEditModeTests(_host);
        ForceLayout();
    }

    void Bind(TargetKind kind, bool expanded = false)
    {
        SetPrivate(_window, "_expanded", expanded);
        InvokePrivate(_window, "BindTarget", TargetDataFor(kind));
        ForceLayout();
    }

    static TargetData TargetDataFor(TargetKind kind)
    {
        if (kind == TargetKind.None)
            return null;
        var identity = new EntityIdentity();
        switch (kind)
        {
            case TargetKind.Player:
                identity.Id = LocalObjectId + 5;
                identity.EntityType = EntityType.Player;
                identity.Name = "ClanPlayer";
                identity.ClanId = 9001;
                break;
            case TargetKind.Mob:
                identity.Id = 9901;
                identity.EntityType = EntityType.Monster;
                identity.NpcId = 20433;
                identity.Name = "FesteringBat";
                break;
        }

        var data = new TargetData(null);
        SetPrivateField(data, "_identity", identity);
        return data;
    }

    void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
    }

    static Vector2 TopLeft(TargetWindow window)
    {
        VisualElement ele = WindowEle(window);
        Rect w = ele.worldBound;
        return new Vector2(w.x, w.y);
    }

    static VisualElement WindowEle(TargetWindow window) =>
        (VisualElement)typeof(L2Window).GetField("_windowEle", F).GetValue(window);

    static void SetPrivate(object target, string name, object value) =>
        SetPrivateField(target, name, value);

    static void SetPrivateField(object target, string fieldName, object value)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo fi = type.GetField(fieldName, F);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail("Field '" + fieldName + "' not found on " + target.GetType().Name);
    }

    static void InvokePrivate(object target, string methodName, params object[] args)
    {
        System.Type[] argTypes = new System.Type[args.Length];
        for (int i = 0; i < args.Length; i++)
            argTypes[i] = args[i]?.GetType() ?? typeof(object);
        MethodInfo mi = target.GetType().GetMethod(methodName, F, null, argTypes, null);
        if (mi == null && args.Length == 1 && args[0] == null)
        {
            mi = target.GetType().GetMethod(
                methodName,
                F,
                null,
                new[] { typeof(TargetData) },
                null);
        }
        Assert.IsNotNull(mi, "Method '" + methodName + "' not found on " + target.GetType().Name);
        mi.Invoke(target, args);
    }
}